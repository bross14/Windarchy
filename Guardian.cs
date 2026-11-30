// Guardián del modo sesión: "Windarchy.exe --guardian <pid>", un proceso aparte y sin interfaz.
// Mientras haya un diario de sesión vigila a Mosaico. Si Mosaico muere, o deja de responder
// durante unos segundos, restaura las ventanas y la barra de tareas como estaban antes de la sesión.
// Termina solo en cuanto no queda ningún diario (salida normal) o tras restaurar.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Guardian
{
    public const string MutexName = "Mosaico_Guardian";
    public const int LimiteColgado = 3;   // comprobaciones seguidas (1 s cada una) tras los 5 s que tarda Windows en dar una ventana por colgada

    public enum Paso { Seguir, Restaurar, Salir }

    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

    static bool HayDiarios { get { return DiarioSesion.Existe || File.Exists(DiarioSesion.FileDentro); } }

    // Decisión pura (se prueba en --pruebas).
    public static Paso Decidir(bool vivo, int segundosColgado, bool hayDiarios)
    {
        if (!hayDiarios) return Paso.Salir;
        if (!vivo) return Paso.Restaurar;
        if (segundosColgado >= LimiteColgado) return Paso.Restaurar;
        return Paso.Seguir;
    }

    // Lanza el guardián si no hay ya uno en marcha.
    public static void Lanzar()
    {
        try
        {
            Mutex m;
            if (Mutex.TryOpenExisting(MutexName, out m)) { m.Dispose(); return; }
            // Con shell: un exe con permiso de accesibilidad (UIAccess) no se puede lanzar con CreateProcess.
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--guardian " + Process.GetCurrentProcess().Id) { UseShellExecute = true });
        }
        catch (Exception e) { Log.Error("lanzar guardián", e); }
    }

    // ¿La interfaz de Mosaico responde? Se mira su ventana de la barra (título "Mosaico").
    static bool Colgado(int pid)
    {
        IntPtr bar = IntPtr.Zero;
        Native.EnumWindows(delegate (IntPtr h, IntPtr l)
        {
            uint p; Native.GetWindowThreadProcessId(h, out p);
            if (p == pid && Native.Title(h) == "Mosaico") { bar = h; return false; }
            return true;
        }, IntPtr.Zero);
        if (bar == IntPtr.Zero) return false;
        if (IsHungAppWindow(bar)) return true;
        IntPtr r;
        return SendMessageTimeout(bar, 0, IntPtr.Zero, IntPtr.Zero, 0x0002, 2000, out r) == IntPtr.Zero;   // WM_NULL, SMTO_ABORTIFHUNG
    }

    public static int Run(string pidArg)
    {
        int pid;
        if (!int.TryParse(pidArg, out pid)) return 2;
        bool creado;
        using (var mutex = new Mutex(true, MutexName, out creado))
        {
            if (!creado) return 0;
            Process proc = null;
            try { proc = Process.GetProcessById(pid); } catch { }
            Log.Write("Guardián vigilando a Mosaico (pid " + pid + ")");
            int colgado = 0;
            while (true)
            {
                bool vivo = proc != null && !proc.WaitForExit(1000);
                if (proc == null) Thread.Sleep(1000);
                colgado = vivo && Colgado(pid) ? colgado + 1 : 0;
                var paso = Decidir(vivo, colgado, HayDiarios);
                if (paso == Paso.Salir) break;
                if (paso == Paso.Restaurar)
                {
                    Log.Write(vivo ? "Guardián: Mosaico no responde; se restaura la sesión" : "Guardián: Mosaico se ha cerrado sin salir de la sesión; se restaura");
                    DiarioSesion.Restaurar();
                    break;
                }
            }
            Log.Write("Guardián terminado");
        }
        return 0;
    }
}
