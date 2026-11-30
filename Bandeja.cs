// Bandeja del sistema dentro de la barra de Mosaico (solo en el modo sesión).
// Las apps entregan sus iconos con Shell_NotifyIcon, que busca la ventana "Shell_TrayWnd" y le manda un
// WM_COPYDATA. Durante la sesión Mosaico crea su propia Shell_TrayWnd (encima en el orden Z, así la encuentran
// primero), avisa con "TaskbarCreated" para que todas las apps vuelvan a mandar sus iconos, los dibuja en la barra
// y REENVÍA todo a la bandeja real de explorer. Así, al salir de la sesión (o si Mosaico muere), explorer sigue
// teniendo todos los iconos al día. Los mensajes de las barras (SHAppBarMessage) también pasan por aquí y se
// reenvían tal cual a explorer, que es quien responde.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class TrayIcon
{
    public uint HWnd, UID, CallbackMessage, Version;
    public IntPtr Icon;          // copia propia del icono (CopyIcon): la app puede destruir el suyo
    public string Tip = "";
    public bool Hidden, HasGuid;
    public Guid Guid;
    public Rectangle Rect;       // dónde está dibujado en la barra (pantalla); lo pone la barra al pintarse
}

// Contenido de un WM_COPYDATA de Shell_NotifyIcon (TRAYNOTIFYDATA con NOTIFYICONDATA de handles de 32 bits).
class TrayMessage
{
    public uint Message, Flags, HWnd, UID, CallbackMessage, HIcon, State, StateMask, Version;
    public string Tip = "", Info = "", InfoTitle = "";
    public Guid Guid;
}

static class TrayHost
{
    public const int Signature = 0x34753423;
    public const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETFOCUS = 3, NIM_SETVERSION = 4;
    public const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_INFO = 0x10, NIF_GUID = 0x20;

    delegate IntPtr WndProcDel(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASSEX
    {
        public uint cbSize, style; public WndProcDel lpfnWndProc; public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
    }
    [StructLayout(LayoutKind.Sequential)] struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr info);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    static readonly WndProcDel proc = WndProc;
    static bool registered;
    static volatile IntPtr hwnd;
    static System.Threading.Thread hilo;   // la ventana vive en su propio hilo: si explorer tarda, Mosaico no se congela
    static Control ui;                     // hilo de la interfaz, para tocar la lista de iconos y la barra
    static IntPtr explorerCache; static DateTime explorerVisto;
    public static readonly List<TrayIcon> Icons = new List<TrayIcon>();
    public static DateTime IgnoreTaskbarCreatedUntil = DateTime.MinValue;
    public static bool Active { get { return hwnd != IntPtr.Zero; } }
    public static IntPtr Handle { get { return hwnd; } }
    static readonly uint TaskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

    // La bandeja de verdad: la Shell_TrayWnd de explorer (nunca la nuestra).
    public static IntPtr Explorer()
    {
        IntPtr found = IntPtr.Zero;
        Native.EnumWindows(delegate (IntPtr h, IntPtr l)
        {
            if (h != hwnd && Native.Class(h) == "Shell_TrayWnd" && EsDeExplorer(h)) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static bool EsDeExplorer(IntPtr h)
    {
        try
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            return string.Equals(Process.GetProcessById((int)pid).ProcessName, "explorer", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    // ---------------- arranque y parada ----------------
    // Se llama desde el hilo de la interfaz. La ventana y su bucle de mensajes van en un hilo aparte.
    public static void Start()
    {
        if (Active || hilo != null) return;
        ui = Shell.Primary;
        var r = Shell.Primary != null ? Shell.Primary.RectangleToScreen(Shell.Primary.ClientRectangle) : Screen.PrimaryScreen.Bounds;
        BarRect = r;
        var listo = new System.Threading.ManualResetEvent(false);
        hilo = new System.Threading.Thread(delegate () { Bucle(r, listo); }) { IsBackground = true, Name = "Bandeja" };
        hilo.SetApartmentState(System.Threading.ApartmentState.STA);
        hilo.Start();
        listo.WaitOne(3000);
        Log.Write(Active ? "Bandeja de Mosaico activa" : "Bandeja: no se pudo iniciar");
        if (!Active) return;
        var cuenta = new Timer { Interval = 5000 };
        cuenta.Tick += delegate
        {
            cuenta.Stop(); cuenta.Dispose();
            if (Active) Log.Write("Bandeja: " + Icons.Count + " iconos (" + Visible().Count + " visibles): " + string.Join(", ", Icons.Select(i => i.Tip.Split('\n')[0]).Where(s => s.Length > 0).Take(12).ToArray()));
        };
        cuenta.Start();
    }

    static void Bucle(Rectangle r, System.Threading.ManualResetEvent listo)
    {
        Timer encima = null;
        try
        {
            var inst = Marshal.GetHINSTANCE(typeof(TrayHost).Module);
            if (!registered)
            {
                var wc = new WNDCLASSEX { cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX)), lpfnWndProc = proc, hInstance = inst, lpszClassName = "Shell_TrayWnd" };
                if (RegisterClassEx(ref wc) == 0 && Marshal.GetLastWin32Error() != 1410) { listo.Set(); return; }
                registered = true;
            }
            // Oculta, sin activarse y encima en el orden Z: así FindWindow("Shell_TrayWnd") nos encuentra antes que a explorer.
            hwnd = CreateWindowEx(0x80 | 0x08 | 0x08000000, "Shell_TrayWnd", "", 0x80000000, r.X, r.Y, r.Width, r.Height, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            if (hwnd == IntPtr.Zero) { listo.Set(); return; }
            ChangeWindowMessageFilterEx(hwnd, 0x4A, 1, IntPtr.Zero);   // WM_COPYDATA desde apps de nivel normal
            Encima();
            encima = new Timer { Interval = 1000 }; encima.Tick += delegate { Encima(); }; encima.Start();
            listo.Set();
            // Que todas las apps vuelvan a mandar sus iconos (ahora nos llegan a nosotros y los reenviamos).
            IgnoreTaskbarCreatedUntil = DateTime.Now.AddSeconds(3);
            SendNotifyMessage(new IntPtr(0xffff), TaskbarCreated, IntPtr.Zero, IntPtr.Zero);
            Application.Run(new ApplicationContext());   // hasta WM_DESTROY
        }
        catch (Exception e) { Log.Error("bandeja: hilo", e); }
        finally
        {
            if (encima != null) encima.Dispose();
            if (hwnd != IntPtr.Zero) { try { DestroyWindow(hwnd); } catch { } hwnd = IntPtr.Zero; }
            listo.Set();
        }
    }

    static void Encima() { if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }

    // Desde el hilo de la interfaz (o al cerrar). Cierra la ventana en su hilo y libera los iconos.
    public static void Stop()
    {
        var h = hwnd; var t = hilo;
        if (h != IntPtr.Zero) { PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }   // WM_CLOSE
        if (t != null) { try { if (!t.Join(2000)) Log.Write("Bandeja: el hilo no terminó a tiempo"); } catch { } }
        bool habia = h != IntPtr.Zero;
        hwnd = IntPtr.Zero; hilo = null;
        PararReenvio();   // lo que quede en la cola se termina de reenviar a explorer
        lock (rectLock)
        {
            foreach (var i in Icons) if (i.Icon != IntPtr.Zero) try { DestroyIcon(i.Icon); } catch { }
            Icons.Clear();
        }
        if (habia) Log.Write("Bandeja de Mosaico parada");
        try { Shell.Invalidate(); } catch { }
    }

    // ---------------- mensajes (hilo de la bandeja) ----------------
    static IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        try
        {
            if (m == 0x10) { DestroyWindow(h); return IntPtr.Zero; }                                  // WM_CLOSE
            if (m == 0x02) { hwnd = IntPtr.Zero; Application.ExitThread(); return IntPtr.Zero; }      // WM_DESTROY
            if (m == 0x4A && l != IntPtr.Zero)   // WM_COPYDATA
            {
                var cds = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT));
                if (cds.dwData.ToInt64() == 1 && cds.lpData != IntPtr.Zero && cds.cbData >= 8)
                {
                    var data = new byte[cds.cbData]; Marshal.Copy(cds.lpData, data, 0, cds.cbData);
                    Encolar(w, data);   // explorer también se entera (para cuando se salga), en segundo plano
                    var tm = Parse(data);
                    if (tm != null)
                    {
                        // El icono se copia YA: la app puede destruir el suyo en cuanto le respondamos.
                        IntPtr copy = IntPtr.Zero;
                        if ((tm.Flags & NIF_ICON) != 0 && tm.HIcon != 0) try { copy = CopyIcon(new IntPtr(unchecked((int)tm.HIcon))); } catch { }
                        var c = ui;
                        if (c != null && c.IsHandleCreated) c.BeginInvoke(new Action(delegate { if (Active) Apply(tm, copy); else if (copy != IntPtr.Zero) DestroyIcon(copy); }));
                        return new IntPtr(1);
                    }
                }
                // Preguntas de posición: explorer diría "abajo" (su barra oculta) y los menús de las apps saldrían
                // cortados hacia arriba. Responde Mosaico: la barra está arriba y cada icono donde se dibuja.
                if (cds.lpData != IntPtr.Zero && cds.cbData > 0)
                {
                    var data = new byte[cds.cbData]; Marshal.Copy(cds.lpData, data, 0, cds.cbData);
                    long dw = cds.dwData.ToInt64();                    if (dw == 3) { int r3; if (IconRectAnswer(data, out r3)) return new IntPtr(r3); }
                    if (dw == 0 && AnswerTaskbarPos(data)) return new IntPtr(1);
                }
                return Forward(m, w, l, 2000);   // barras (SHAppBarMessage) y lo demás: responde explorer
            }
        }
        catch (Exception e) { Log.Error("bandeja: mensaje", e); }
        return DefWindowProc(h, m, w, l);
    }

    // ---- posición del icono (Shell_NotifyIconGetRect: WM_COPYDATA dwData=3) ----
    // Datos: magic, mensaje (1 = arriba-izquierda, 2 = abajo-derecha), cbSize, relleno, hWnd (32 bits), uID, guid.
    static readonly object rectLock = new object();
    public static Rectangle BarRect;   // barra principal de Mosaico, en pantalla

    public static bool IconRectAnswer(byte[] d, out int result)
    {
        result = 0;
        if (d.Length < 24) return false;
        int msg = BitConverter.ToInt32(d, 4); uint h = BitConverter.ToUInt32(d, 16), uid = BitConverter.ToUInt32(d, 20);
        Guid g = Guid.Empty; if (d.Length >= 40) { var gb = new byte[16]; Array.Copy(d, 24, gb, 0, 16); g = new Guid(gb); }
        Rectangle r = Rectangle.Empty;
        lock (rectLock)
        {
            var ic = g != Guid.Empty ? Icons.FirstOrDefault(i => i.HasGuid && i.Guid == g) : null;
            if (ic == null) ic = Icons.FirstOrDefault(i => i.HWnd == h && i.UID == uid);
            if (ic != null) r = ic.Rect;
        }
        if (r.IsEmpty) return false;   // no lo tenemos dibujado: que conteste explorer
        result = msg == 2 ? MakeLong(r.Right, r.Bottom) : MakeLong(r.Left, r.Top);
        return true;
    }

    public static int MakeLong(int lo, int hi) { return (lo & 0xFFFF) | ((hi & 0xFFFF) << 16); }

    public static void SetRects(List<TrayIcon> shown, List<Rectangle> screenRects)
    {
        lock (rectLock)
        {
            foreach (var i in Icons) i.Rect = Rectangle.Empty;
            for (int k = 0; k < shown.Count && k < screenRects.Count; k++) shown[k].Rect = screenRects[k];
        }
    }

    // ---- ABM_GETTASKBARPOS (WM_COPYDATA dwData=0) ----
    // Windows 11 (visto en 26300): 64 bytes = abd (40) + dwMessage (@40) + relleno + hSharedMemory de 64 bits (@48)
    // + dwSourceProcessId (@56). Versión antigua: 56 bytes con handle de 32 bits (@44) y pid (@48).
    // La respuesta se escribe en la memoria compartida del que pregunta: borde superior y rectángulo de la barra.
    public static bool AppBarFields(byte[] d, out uint msg, out long hShared, out uint pid)
    {
        msg = 0; hShared = 0; pid = 0;
        if (d.Length == 64) { msg = BitConverter.ToUInt32(d, 40); hShared = BitConverter.ToInt64(d, 48); pid = BitConverter.ToUInt32(d, 56); return true; }
        if (d.Length == 56) { msg = BitConverter.ToUInt32(d, 40); hShared = BitConverter.ToUInt32(d, 44); pid = BitConverter.ToUInt32(d, 48); return true; }
        return false;
    }
    [DllImport("shlwapi.dll", EntryPoint = "#8")] static extern IntPtr SHLockShared(IntPtr h, uint pid);
    [DllImport("shlwapi.dll", EntryPoint = "#9")] static extern bool SHUnlockShared(IntPtr p);

    static bool AnswerTaskbarPos(byte[] d)
    {
        uint msg, pid; long hShared;
        if (!AppBarFields(d, out msg, out hShared, out pid) || msg != 5 || BarRect.IsEmpty || hShared == 0) return false;   // 5 = ABM_GETTASKBARPOS
        IntPtr p = SHLockShared(new IntPtr(hShared), pid);
        if (p == IntPtr.Zero) return false;
        try
        {
            Marshal.WriteInt32(p, 12, 1);   // uEdge = ABE_TOP
            Marshal.WriteInt32(p, 16, BarRect.Left); Marshal.WriteInt32(p, 20, BarRect.Top);
            Marshal.WriteInt32(p, 24, BarRect.Right); Marshal.WriteInt32(p, 28, BarRect.Bottom);
        }
        finally { SHUnlockShared(p); }
        return true;
    }

    // Reenvío de iconos a explorer en un hilo aparte: al entrar en la sesión todas las apps mandan sus iconos a la
    // vez y, reenviándolos uno a uno en el hilo de la bandeja, las consultas de las barras esperaban segundos.
    static System.Collections.Concurrent.BlockingCollection<KeyValuePair<IntPtr, byte[]>> cola;
    static System.Threading.Thread reenvio;

    static void Encolar(IntPtr w, byte[] data)
    {
        var c = cola;
        if (c == null || c.IsAddingCompleted)
        {
            c = cola = new System.Collections.Concurrent.BlockingCollection<KeyValuePair<IntPtr, byte[]>>();
            reenvio = new System.Threading.Thread(delegate () { Reenviar(c); }) { IsBackground = true, Name = "Bandeja-reenvio" };
            reenvio.Start();
        }
        try { c.Add(new KeyValuePair<IntPtr, byte[]>(w, data)); } catch { }
    }

    static void Reenviar(System.Collections.Concurrent.BlockingCollection<KeyValuePair<IntPtr, byte[]>> c)
    {
        try
        {
            foreach (var kv in c.GetConsumingEnumerable())
            {
                var buf = Marshal.AllocHGlobal(kv.Value.Length);
                var cds = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(COPYDATASTRUCT)));
                try
                {
                    Marshal.Copy(kv.Value, 0, buf, kv.Value.Length);
                    Marshal.StructureToPtr(new COPYDATASTRUCT { dwData = new IntPtr(1), cbData = kv.Value.Length, lpData = buf }, cds, false);
                    var ex = Explorer();
                    IntPtr r; if (ex != IntPtr.Zero) SendMessageTimeout(ex, 0x4A, kv.Key, cds, 0x0002, 1000, out r);
                }
                finally { Marshal.FreeHGlobal(cds); Marshal.FreeHGlobal(buf); }
            }
        }
        catch (Exception e) { Log.Error("bandeja: reenvío", e); }
    }

    static void PararReenvio() { var c = cola; if (c != null) try { c.CompleteAdding(); } catch { } }

    static IntPtr Forward(uint m, IntPtr w, IntPtr l, uint timeout)
    {
        // La ventana de explorer se busca como mucho cada 5 s: buscarla en cada mensaje es lento.
        if (explorerCache == IntPtr.Zero || !Native.IsWindow(explorerCache) || (DateTime.Now - explorerVisto).TotalSeconds > 5)
        { explorerCache = Explorer(); explorerVisto = DateTime.Now; }
        if (explorerCache == IntPtr.Zero) return IntPtr.Zero;
        IntPtr r; SendMessageTimeout(explorerCache, m, w, l, 0x0002, timeout, out r);
        return r;
    }

    // Lee TRAYNOTIFYDATA (firma, mensaje, NOTIFYICONDATA de 32 bits). Devuelve null si no lo es.
    public static TrayMessage Parse(byte[] d)
    {
        if (d == null || d.Length < 8 + 24 || BitConverter.ToInt32(d, 0) != Signature) return null;
        Func<int, uint> U = off => off + 4 <= d.Length ? BitConverter.ToUInt32(d, off) : 0u;
        Func<int, int, string> S = (off, chars) =>
        {
            if (off >= d.Length) return "";
            int n = Math.Min(chars * 2, d.Length - off);
            string s = System.Text.Encoding.Unicode.GetString(d, off, n);
            int z = s.IndexOf('\0'); return z >= 0 ? s.Substring(0, z) : s;
        };
        const int b = 8;   // NOTIFYICONDATA empieza tras firma y mensaje
        var t = new TrayMessage
        {
            Message = U(4), HWnd = U(b + 4), UID = U(b + 8), Flags = U(b + 12), CallbackMessage = U(b + 16), HIcon = U(b + 20),
            Tip = S(b + 24, 128), State = U(b + 280), StateMask = U(b + 284), Info = S(b + 288, 256), Version = U(b + 800),
            InfoTitle = S(b + 804, 64)
        };
        if (d.Length >= b + 952) { var g = new byte[16]; Array.Copy(d, b + 936, g, 0, 16); t.Guid = new Guid(g); }
        return t;
    }

    static TrayIcon Find(TrayMessage t)
    {
        if ((t.Flags & NIF_GUID) != 0 && t.Guid != Guid.Empty) return Icons.FirstOrDefault(i => i.HasGuid && i.Guid == t.Guid);
        return Icons.FirstOrDefault(i => i.HWnd == t.HWnd && i.UID == t.UID);
    }

    // Aplica el mensaje a la lista (hilo de la interfaz). Se prueba en --pruebas.
    // copy: copia del icono ya hecha en el hilo de la bandeja (o Zero); pasa a ser de la lista o se destruye.
    public static bool Apply(TrayMessage t) { return Apply(t, IntPtr.Zero); }

    // La lista también la lee el hilo de la bandeja (posición de iconos): todo cambio va bajo el mismo cerrojo.
    public static bool Apply(TrayMessage t, IntPtr copy) { lock (rectLock) return ApplyCore(t, copy); }

    static bool ApplyCore(TrayMessage t, IntPtr copy)
    {
        var ic = Find(t);
        switch (t.Message)
        {
            case NIM_ADD:
                if (ic != null) { Update(ic, t, copy); break; }   // tras TaskbarCreated vuelve a llegar: se actualiza
                ic = new TrayIcon { HWnd = t.HWnd, UID = t.UID, HasGuid = (t.Flags & NIF_GUID) != 0 && t.Guid != Guid.Empty, Guid = t.Guid };
                Update(ic, t, copy); Icons.Add(ic); break;
            case NIM_MODIFY:
                if (ic == null) { if (copy != IntPtr.Zero) try { DestroyIcon(copy); } catch { } return false; }
                Update(ic, t, copy); break;
            case NIM_DELETE:
                if (ic == null) return false;
                if (ic.Icon != IntPtr.Zero) try { DestroyIcon(ic.Icon); } catch { }
                Icons.Remove(ic); break;
            case NIM_SETVERSION:
                if (ic == null) return false;
                ic.Version = t.Version; break;
            case NIM_SETFOCUS: break;
            default: return false;
        }
        try { Shell.Invalidate(); } catch { }
        return true;
    }

    static void Update(TrayIcon ic, TrayMessage t, IntPtr copy)
    {
        if ((t.Flags & NIF_MESSAGE) != 0) ic.CallbackMessage = t.CallbackMessage;
        if ((t.Flags & NIF_TIP) != 0) ic.Tip = t.Tip;
        if ((t.Flags & NIF_STATE) != 0 && (t.StateMask & 1) != 0) ic.Hidden = (t.State & 1) != 0;
        if ((t.Flags & NIF_ICON) != 0)
        {
            if (ic.Icon != IntPtr.Zero) try { DestroyIcon(ic.Icon); } catch { }
            ic.Icon = copy;
        }
        else if (copy != IntPtr.Zero) try { DestroyIcon(copy); } catch { }
        if ((t.Flags & NIF_INFO) != 0 && t.Info.Length > 0 && Active)
            try { Shell.Osd((t.InfoTitle.Length > 0 ? t.InfoTitle + ": " : "") + t.Info, -1); } catch { }
    }

    public static List<TrayIcon> Visible() { lock (rectLock) return Icons.Where(i => !i.Hidden && i.Icon != IntPtr.Zero).ToList(); }

    // Mensajes de ratón que espera la app, según su versión de Shell_NotifyIcon.
    public static List<KeyValuePair<IntPtr, IntPtr>> ClickMessages(TrayIcon ic, bool left, bool doble, Point p)
    {
        var l = new List<KeyValuePair<IntPtr, IntPtr>>();
        uint[] evs = left ? (doble ? new uint[] { 0x203, 0x202 } : new uint[] { 0x201, 0x202 }) : new uint[] { 0x204, 0x205 };
        if (ic.Version >= 4)
        {
            var list = evs.ToList(); list.Add(left ? 0x400u : 0x7Bu);   // NIN_SELECT o WM_CONTEXTMENU
            var w = new IntPtr((p.X & 0xFFFF) | ((p.Y & 0xFFFF) << 16));
            foreach (var e in list) l.Add(new KeyValuePair<IntPtr, IntPtr>(w, new IntPtr((int)(e | (ic.UID << 16)))));
        }
        else foreach (var e in evs) l.Add(new KeyValuePair<IntPtr, IntPtr>(new IntPtr(unchecked((int)ic.UID)), new IntPtr((int)e)));
        return l;
    }

    static TrayIcon lastClicked; static DateTime lastClick;

    public static void Click(TrayIcon ic, bool left, Point screen)
    {
        try
        {
            var target = new IntPtr(unchecked((int)ic.HWnd));
            if (!Native.IsWindow(target)) { lock (rectLock) Icons.Remove(ic); Shell.Invalidate(); return; }
            bool doble = left && ic == lastClicked && (DateTime.Now - lastClick).TotalMilliseconds <= SystemInformation.DoubleClickTime;
            lastClicked = ic; lastClick = DateTime.Now;
            uint pid; Native.GetWindowThreadProcessId(target, out pid);
            AllowSetForegroundWindow((int)pid);   // para que la app pueda mostrar su menú delante
            foreach (var kv in ClickMessages(ic, left, doble, screen)) PostMessage(target, ic.CallbackMessage, kv.Key, kv.Value);
        }
        catch (Exception e) { Log.Error("bandeja: clic", e); }
    }
}
