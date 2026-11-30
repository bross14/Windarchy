// Modo sesión (opción D: sesión inmersiva en el mismo escritorio).
// Entrar: se anotan en sesion.diario todas las ventanas actuales y el estado de la barra de tareas,
// se apartan (SW_HIDE), se oculta la barra de tareas y los iconos del escritorio y Mosaico empieza
// con escritorios vacíos. Salir: se invierte. Si Mosaico muere, se cuelga o el equipo se apaga a
// medias, "Windarchy.exe --restaurar" (o el siguiente arranque) lo deja todo como estaba.
// Restaurar es idempotente: ejecutarlo dos veces no hace daño.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[StructLayout(LayoutKind.Sequential)]
struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT ptMin, ptMax; public RECT rcNormal; }

class EntradaDiario
{
    public long Hwnd; public uint Pid; public string Clase = ""; public int Mostrar;
    public int X, Y, Ancho, Alto;
    public int Origen;   // 0 = estaba visible; 1 = ya la tenía oculta un escritorio o el cajón de Mosaico
}

static class DiarioSesion
{
    public const string Cabecera = "mosaico-sesion";
    public const int Version = 1;

    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

    public static string FilePath { get { return Path.Combine(Config.Dir, "sesion.diario"); } }          // ventanas de fuera
    public static string FileDentro { get { return Path.Combine(Config.Dir, "sesion-dentro.diario"); } } // ventanas de la sesión, al salir
    public static bool Existe { get { return File.Exists(FilePath); } }

    // ---- formato de texto (separado por tabuladores, una ventana por línea) ----
    public static List<string> Serializar(int barra, int iconos, IEnumerable<EntradaDiario> entradas)
    {
        var l = new List<string> { Cabecera + "\t" + Version + "\tbarra=" + barra + "\ticonos=" + iconos + "\t" + DateTime.Now.ToString("s", CultureInfo.InvariantCulture) };
        foreach (var e in entradas)
            l.Add(string.Join("\t", new[] { e.Hwnd.ToString(), e.Pid.ToString(), Limpiar(e.Clase), e.Mostrar.ToString(), e.X.ToString(), e.Y.ToString(), e.Ancho.ToString(), e.Alto.ToString(), e.Origen.ToString() }));
        return l;
    }

    static string Limpiar(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

    // Devuelve false si no es un diario válido. Las líneas dañadas se saltan. barra/iconos = -1: no tocar.
    public static bool Analizar(IList<string> lineas, out int barra, out int iconos, out List<EntradaDiario> entradas)
    {
        barra = -1; iconos = -1; entradas = new List<EntradaDiario>();
        if (lineas == null || lineas.Count == 0) return false;
        var cab = lineas[0].Split('\t');
        if (cab.Length < 3 || cab[0] != Cabecera) return false;
        for (int i = 2; i < cab.Length; i++)
        {
            if (cab[i].StartsWith("barra=")) int.TryParse(cab[i].Substring(6), out barra);
            else if (cab[i].StartsWith("iconos=")) int.TryParse(cab[i].Substring(7), out iconos);
        }
        for (int i = 1; i < lineas.Count; i++)
        {
            var p = lineas[i].Split('\t');
            if (p.Length < 8) continue;
            var e = new EntradaDiario(); bool ok = true;
            ok &= long.TryParse(p[0], out e.Hwnd); ok &= uint.TryParse(p[1], out e.Pid); e.Clase = p[2];
            ok &= int.TryParse(p[3], out e.Mostrar);
            ok &= int.TryParse(p[4], out e.X); ok &= int.TryParse(p[5], out e.Y); ok &= int.TryParse(p[6], out e.Ancho); ok &= int.TryParse(p[7], out e.Alto);
            if (p.Length > 8) int.TryParse(p[8], out e.Origen);
            if (ok && e.Hwnd != 0) entradas.Add(e);
        }
        return true;
    }

    // ---- captura y escritura ----
    public static EntradaDiario Capturar(IntPtr h, int origen)
    {
        var wp = new WINDOWPLACEMENT(); wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
        if (!GetWindowPlacement(h, ref wp)) return null;
        uint pid; Native.GetWindowThreadProcessId(h, out pid);
        int mostrar = wp.showCmd;
        if (origen == 0 && !Native.IsWindowVisible(h)) mostrar = 0;    // oculta por otro programa: no la mostramos
        if (origen == 1 && mostrar == 0) mostrar = 4;
        return new EntradaDiario
        {
            Hwnd = h.ToInt64(), Pid = pid, Clase = Native.Class(h), Mostrar = mostrar, Origen = origen,
            X = wp.rcNormal.Left, Y = wp.rcNormal.Top, Ancho = wp.rcNormal.Right - wp.rcNormal.Left, Alto = wp.rcNormal.Bottom - wp.rcNormal.Top
        };
    }

    // Escritura atómica: archivo temporal volcado a disco y luego reemplazo.
    public static void Escribir(string ruta, int barra, int iconos, IEnumerable<EntradaDiario> entradas)
    {
        string tmp = ruta + ".tmp";
        var bytes = Encoding.UTF8.GetBytes(string.Join("\r\n", Serializar(barra, iconos, entradas).ToArray()) + "\r\n");
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        { fs.Write(bytes, 0, bytes.Length); fs.Flush(true); }
        if (File.Exists(ruta)) File.Replace(tmp, ruta, null); else File.Move(tmp, ruta);
    }

    // ---- restauración ----
    // Emergencia: restaura los dos diarios y muestra también lo que tenían ocultos los escritorios.
    public static int Restaurar() { int a = Restaurar(FilePath, true), b = Restaurar(FileDentro, true); return a < 0 && b < 0 ? -1 : Math.Max(a, 0) + Math.Max(b, 0); }

    // Devuelve cuántas ventanas se restauraron, o -1 si no había diario.
    // todas=false (salida normal): las de Origen 1 siguen ocultas en su escritorio de Mosaico.
    public static int Restaurar(string ruta, bool todas)
    {
        if (!File.Exists(ruta)) return -1;
        int hechas = 0;
        try
        {
            int barra, iconos; List<EntradaDiario> entradas;
            if (!Analizar(File.ReadAllLines(ruta), out barra, out iconos, out entradas))
            {
                Log.Write("Diario de sesión no válido; se aparta como " + Path.GetFileName(ruta) + ".danado");
                Apartar(ruta);
                return 0;
            }
            foreach (var e in entradas) if ((todas || e.Origen == 0) && RestaurarVentana(e)) hechas++;
            if (barra >= 0) RestaurarBarra(barra);
            if (iconos == 1) MostrarIconos(true);
            File.Delete(ruta);
            Log.Write("Sesión restaurada (" + Path.GetFileName(ruta) + "): " + hechas + " de " + entradas.Count + " ventanas");
        }
        catch (Exception ex) { Log.Error("restaurar sesión", ex); }
        return hechas;
    }

    // Solo toca la ventana si sigue siendo la misma: mismo proceso y misma clase (los HWND se reutilizan).
    public static bool EsLaMisma(IntPtr h, EntradaDiario e)
    {
        if (!Native.IsWindow(h)) return false;
        uint pid; Native.GetWindowThreadProcessId(h, out pid);
        return pid == e.Pid && Native.Class(h) == e.Clase;
    }

    static bool RestaurarVentana(EntradaDiario e)
    {
        var h = new IntPtr(e.Hwnd);
        if (!EsLaMisma(h, e) || e.Mostrar == 0) return false;
        var wp = new WINDOWPLACEMENT(); wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
        if (!GetWindowPlacement(h, ref wp)) return false;
        // Sin robar el foco: normal → SW_SHOWNOACTIVATE, minimizada → SW_SHOWMINNOACTIVE.
        wp.showCmd = e.Mostrar == 3 ? 3 : (e.Mostrar == 2 || e.Mostrar == 6 || e.Mostrar == 7) ? 7 : 4;
        wp.flags = 0;
        if (e.Ancho > 0 && e.Alto > 0)
        {
            var r = AjustarAPantalla(new Rectangle(e.X, e.Y, e.Ancho, e.Alto),
                                     Screen.AllScreens.Select(s => s.Bounds).ToArray(), Screen.PrimaryScreen.WorkingArea);
            wp.rcNormal.Left = r.X; wp.rcNormal.Top = r.Y; wp.rcNormal.Right = r.Right; wp.rcNormal.Bottom = r.Bottom;
        }
        return SetWindowPlacement(h, ref wp);
    }

    // Si la ventana estaba en un monitor que ya no está (o casi fuera de pantalla), se centra en el principal.
    public static Rectangle AjustarAPantalla(Rectangle r, Rectangle[] pantallas, Rectangle principal)
    {
        foreach (var p in pantallas)
        {
            var i = Rectangle.Intersect(r, p);
            if (i.Width >= 100 && i.Height >= 50) return r;
        }
        int w = Math.Min(r.Width, principal.Width), h = Math.Min(r.Height, principal.Height);
        return new Rectangle(principal.X + (principal.Width - w) / 2, principal.Y + (principal.Height - h) / 2, w, h);
    }

    // ---- barra de tareas de Windows ----
    static APPBARDATA Abd()
    {
        var abd = new APPBARDATA(); abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = TrayHost.Explorer();   // la de explorer, nunca la bandeja propia de Mosaico
        return abd;
    }

    static List<IntPtr> Bandejas()
    {
        var l = new List<IntPtr>();
        Native.EnumWindows(delegate (IntPtr h, IntPtr p)
        {
            string c = Native.Class(h);
            if ((c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") && h != TrayHost.Handle && TrayHost.EsDeExplorer(h)) l.Add(h);
            return true;
        }, IntPtr.Zero);
        return l;
    }

    public static int EstadoBarra() { var abd = Abd(); return (int)Native.SHAppBarMessage(4, ref abd); }   // ABM_GETSTATE

    // Ocultación total: autoocultar (libera el área de trabajo) + ventanas ocultas (no asoman con el ratón).
    public static void OcultarBarra(int estado)
    {
        try
        {
            var abd = Abd(); abd.lParam = new IntPtr(estado | 1); Native.SHAppBarMessage(10, ref abd);
            foreach (var h in Bandejas()) Native.ShowWindow(h, 0);
        }
        catch (Exception ex) { Log.Error("ocultar barra de tareas", ex); }
    }

    static void RestaurarBarra(int estado)
    {
        try
        {
            foreach (var h in Bandejas()) if (!Native.IsWindowVisible(h)) Native.ShowWindow(h, 8);
            var abd = Abd(); abd.lParam = new IntPtr(estado); Native.SHAppBarMessage(10, ref abd);   // ABM_SETSTATE
        }
        catch (Exception ex) { Log.Error("restaurar barra de tareas", ex); }
    }

    // ---- iconos del escritorio (la vista de lista dentro de SHELLDLL_DefView) ----
    static IntPtr Iconos()
    {
        IntPtr dv = FindWindowEx(Native.FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
        if (dv == IntPtr.Zero)
            Native.EnumWindows(delegate (IntPtr h, IntPtr p)
            {
                if (Native.Class(h) != "WorkerW") return true;
                dv = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                return dv == IntPtr.Zero;
            }, IntPtr.Zero);
        return dv == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(dv, IntPtr.Zero, "SysListView32", null);
    }

    public static int IconosVisibles() { var h = Iconos(); return h == IntPtr.Zero ? -1 : Native.IsWindowVisible(h) ? 1 : 0; }

    public static void MostrarIconos(bool ver)
    {
        try { var h = Iconos(); if (h != IntPtr.Zero) Native.ShowWindow(h, ver ? 8 : 0); } catch { }
    }

    static void Apartar(string ruta)
    {
        try { string d = ruta + ".danado"; if (File.Exists(d)) File.Delete(d); File.Move(ruta, d); } catch { }
    }
}

// Entrar y salir del modo sesión. Todo pasa por el hilo de la interfaz (acción "sesion").
static class Sesion
{
    public static bool Activa;
    static Workspaces.Foto fuera, dentro;           // escritorios de Mosaico de cada lado
    static readonly HashSet<IntPtr> deFuera = new HashSet<IntPtr>();

    public static void Alternar()
    {
        // El guardián ya lo restauró todo (Mosaico estuvo colgado): solo queda ponerse al día.
        if (Activa && !DiarioSesion.Existe)
        {
            Log.Write("Sesión: el guardián ya había restaurado Windows; se sale de la sesión sin tocar ventanas");
            Emergencia();
            Shell.SesionCambio(L.T("Windows", "Windows"));
            return;
        }
        if (Activa) Salir(); else Entrar();
    }

    // Algunas apps (mpv, por ejemplo) se vuelven a mostrar solas justo después de ocultarlas.
    // Durante 2 s se vuelven a apartar; pasado ese tiempo, si una app se muestra sola, se respeta.
    static readonly System.Windows.Forms.Timer insistir = new System.Windows.Forms.Timer { Interval = 250 };
    static readonly HashSet<IntPtr> apartadas = new HashSet<IntPtr>();
    static int vueltas, reocultadas;

    static void Insistir(IEnumerable<IntPtr> ventanas)
    {
        apartadas.Clear(); apartadas.UnionWith(ventanas); vueltas = 0; reocultadas = 0;
        if (insistir.Tag == null) { insistir.Tag = 1; insistir.Tick += delegate { Vuelta(); }; }
        insistir.Stop(); insistir.Start();
    }

    static void Vuelta()
    {
        try
        {
            int n = 0;
            foreach (var h in apartadas) if (Native.IsWindow(h) && Native.IsWindowVisible(h)) { Native.ShowWindow(h, 0); n++; }
            reocultadas += n;
            if (n > 0) Shell.Retile();
            if (++vueltas >= 8)
            {
                insistir.Stop();
                if (reocultadas > 0) Log.Write("Sesión: " + reocultadas + " ventanas se volvieron a mostrar solas y se apartaron de nuevo");
            }
        }
        catch (Exception e) { insistir.Stop(); Log.Error("sesión: volver a apartar", e); }
    }

    static List<EntradaDiario> Anotar(IEnumerable<IntPtr> ventanas, HashSet<IntPtr> ocultasPorMosaico)
    {
        return ventanas.Select(h => DiarioSesion.Capturar(h, ocultasPorMosaico.Contains(h) || !Native.IsWindowVisible(h) ? 1 : 0))
                       .Where(e => e != null).ToList();
    }

    public static void Entrar()
    {
        if (Activa) return;
        var ws = Shell.Ws;
        try
        {
            ws.Refresh();
            var todas = ws.All().Where(Native.IsWindow).ToList();
            var ocultas = new HashSet<IntPtr>(ws.HiddenByUs());
            int barra = DiarioSesion.EstadoBarra();
            // 1) el diario, antes de tocar nada
            DiarioSesion.Escribir(DiarioSesion.FilePath, barra, DiarioSesion.IconosVisibles(), Anotar(todas, ocultas));
            Guardian.Lanzar();
            // 2) apartar
            fuera = ws.Exportar(null);
            deFuera.Clear(); deFuera.UnionWith(todas);
            int vis = 0;
            foreach (var h in todas) if (Native.IsWindowVisible(h)) { vis++; Native.ShowWindow(h, 0); }
            var rebeldes = todas.Where(Native.IsWindowVisible).ToList();
            if (rebeldes.Count > 0) Log.Write("Sesión: " + rebeldes.Count + " de " + vis + " ventanas siguen visibles: " + string.Join(", ", rebeldes.Select(h => Native.Class(h) + " " + h).ToArray()));
            DiarioSesion.OcultarBarra(barra);
            DiarioSesion.MostrarIconos(false);
            // 3) escritorios de la sesión: los de la vez anterior o vacíos
            ws.Importar(dentro ?? new Workspaces.Foto());
            if (dentro != null) DiarioSesion.Restaurar(DiarioSesion.FileDentro, false);
            dentro = null;
            ws.Guardar();
            Activa = true;
            KeyHook.Estricto = true;
            TrayHost.Start();   // iconos de la bandeja en la barra de Mosaico
            Insistir(todas.Where(h => !rebeldes.Contains(h)));
            Log.Write("Entrada en modo sesión: " + todas.Count + " ventanas apartadas");
            Shell.SesionCambio(L.T("Modo sesión", "Session mode"));
        }
        catch (Exception e)
        {
            Log.Error("entrar en sesión", e);
            Emergencia();
        }
    }

    public static void Salir()
    {
        if (!Activa) return;
        var ws = Shell.Ws;
        KeyHook.Estricto = false;
        try { TrayHost.Stop(); } catch { }
        try
        {
            ws.Refresh();
            var mias = ws.All().Where(h => Native.IsWindow(h) && !deFuera.Contains(h)).ToList();
            var ocultas = new HashSet<IntPtr>(ws.HiddenByUs());
            // 1) anotar las ventanas de la sesión, que se quedan apartadas hasta volver
            DiarioSesion.Escribir(DiarioSesion.FileDentro, -1, -1, Anotar(mias, ocultas));
            dentro = ws.Exportar(h => !deFuera.Contains(h));
            foreach (var h in mias) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, 0);
            // 2) volver a Windows tal como estaba
            ws.Importar(fuera ?? new Workspaces.Foto());
            DiarioSesion.Restaurar(DiarioSesion.FilePath, false);
            fuera = null; deFuera.Clear();
            ws.Guardar();
            Activa = false;
            Insistir(mias);
            Log.Write("Salida del modo sesión: " + mias.Count + " ventanas de la sesión apartadas");
            Shell.SesionCambio(L.T("Windows", "Windows"));
        }
        catch (Exception e)
        {
            Log.Error("salir de sesión", e);
            Emergencia();
        }
    }

    // Cierre de Mosaico o error: todo visible, barra de tareas e iconos como estaban.
    // Ctrl+Alt+Mayús+F12: otro proceso (--restaurar) ya está restaurando; aquí solo se pone al día el estado.
    public static void Panico()
    {
        KeyHook.Estricto = false;
        try { TrayHost.Stop(); } catch { }
        try { insistir.Stop(); apartadas.Clear(); } catch { }
        try { if (Activa && fuera != null) Shell.Ws.Importar(fuera); } catch { }
        bool estaba = Activa;
        Activa = false; fuera = null; dentro = null; deFuera.Clear();
        Log.Write("Pánico: " + (estaba ? "se sale de la sesión" : "no había sesión activa; solo se restauran diarios pendientes"));
        Shell.SesionCambio(L.T("Pánico: Windows restaurado", "Panic: Windows restored"));
    }

    public static void Emergencia()
    {
        KeyHook.Estricto = false;
        try { TrayHost.Stop(); } catch { }
        try { insistir.Stop(); apartadas.Clear(); } catch { }
        try { if (Activa && fuera != null) Shell.Ws.Importar(fuera); } catch { }
        try { DiarioSesion.Restaurar(); } catch { }
        Activa = false; fuera = null; dentro = null; deFuera.Clear();
    }
}
