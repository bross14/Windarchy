// Mosaico — núcleo: temas, Win32, idioma, registro de errores, atajos de teclado y arranque.
// Compilar con build.ps1 (usa el csc de .NET Framework 4.x que trae Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// ---------------- Idioma ----------------
static class L
{
    public static bool En;
    public static string T(string es, string en) { return En ? en : es; }
}

// ---------------- Temas ----------------
class ThemeDef
{
    public string Name, Bar, Pill, Surface, Line, Sel, Text, Muted, Accent, Accent2, OnAccent, Bg1, Bg2, Dot;
    public bool Light;
}

static class Theme
{
    public static Color Bar, Pill, Surface, Line, Sel, Text, Muted, Accent, Accent2, OnAccent, Inactive, Bg1, Bg2, Dot, Warn;
    public static bool Light;
    public static string Name = "Mosaico";

    public static readonly ThemeDef[] All =
    {
        new ThemeDef { Name = "Mosaico", Bar = "#0d0f12", Pill = "#171b20", Surface = "#14181c", Line = "#262c32", Sel = "#1f262b", Text = "#d5dde3", Muted = "#8b96a0", Accent = "#1dd3a0", Accent2 = "#7aa2f7", OnAccent = "#0d0f12", Bg1 = "#0b0d10", Bg2 = "#11161a", Dot = "#161c21" },
        new ThemeDef { Name = "Tokyo Night", Bar = "#16161e", Pill = "#1f2335", Surface = "#1a1b26", Line = "#292e42", Sel = "#24283b", Text = "#c0caf5", Muted = "#8189b3", Accent = "#7aa2f7", Accent2 = "#bb9af7", OnAccent = "#16161e", Bg1 = "#13131a", Bg2 = "#1a1b26", Dot = "#1f2335" },
        new ThemeDef { Name = "Catppuccin", Bar = "#11111b", Pill = "#1e1e2e", Surface = "#181825", Line = "#313244", Sel = "#313244", Text = "#cdd6f4", Muted = "#9399b2", Accent = "#cba6f7", Accent2 = "#89b4fa", OnAccent = "#11111b", Bg1 = "#11111b", Bg2 = "#1e1e2e", Dot = "#232334" },
        new ThemeDef { Name = "Gruvbox", Bar = "#1d2021", Pill = "#282828", Surface = "#232525", Line = "#3c3836", Sel = "#32302f", Text = "#ebdbb2", Muted = "#a89984", Accent = "#fabd2f", Accent2 = "#8ec07c", OnAccent = "#1d2021", Bg1 = "#1a1c1d", Bg2 = "#282828", Dot = "#2c2a28" },
        new ThemeDef { Name = "Nord", Bar = "#242933", Pill = "#2e3440", Surface = "#2a303b", Line = "#3b4252", Sel = "#3b4252", Text = "#e5e9f0", Muted = "#9aa3b5", Accent = "#88c0d0", Accent2 = "#b48ead", OnAccent = "#242933", Bg1 = "#20242c", Bg2 = "#2e3440", Dot = "#2b313c" },
        new ThemeDef { Name = "Everforest", Bar = "#1e2326", Pill = "#272e33", Surface = "#232a2e", Line = "#374145", Sel = "#2e383c", Text = "#d3c6aa", Muted = "#9da9a0", Accent = "#a7c080", Accent2 = "#7fbbb3", OnAccent = "#1e2326", Bg1 = "#1b1f22", Bg2 = "#272e33", Dot = "#2a3236" },
        new ThemeDef { Name = "Rosé Pine", Bar = "#191724", Pill = "#1f1d2e", Surface = "#1c1a29", Line = "#26233a", Sel = "#26233a", Text = "#e0def4", Muted = "#908caa", Accent = "#ebbcba", Accent2 = "#c4a7e7", OnAccent = "#191724", Bg1 = "#16141f", Bg2 = "#1f1d2e", Dot = "#221f33" },
        new ThemeDef { Name = "Kanagawa", Bar = "#16161d", Pill = "#1f1f28", Surface = "#1a1a22", Line = "#2a2a37", Sel = "#2a2a37", Text = "#dcd7ba", Muted = "#a6a69c", Accent = "#7e9cd8", Accent2 = "#e6c384", OnAccent = "#16161d", Bg1 = "#131318", Bg2 = "#1f1f28", Dot = "#22222c" },
        new ThemeDef { Name = "Mosaico claro", Bar = "#e9edf1", Pill = "#ffffff", Surface = "#f7f9fb", Line = "#d5dbe1", Sel = "#e3e9ee", Text = "#1f2933", Muted = "#5b6773", Accent = "#0c8a68", Accent2 = "#3b6fd8", OnAccent = "#ffffff", Bg1 = "#e4e9ee", Bg2 = "#f5f7f9", Dot = "#d9dfe5", Light = true },
        new ThemeDef { Name = "Latte", Bar = "#dce0e8", Pill = "#eff1f5", Surface = "#eff1f5", Line = "#ccd0da", Sel = "#dfe3ea", Text = "#4c4f69", Muted = "#5c5f77", Accent = "#8839ef", Accent2 = "#1e66f5", OnAccent = "#ffffff", Bg1 = "#dce0e8", Bg2 = "#eff1f5", Dot = "#ccd0da", Light = true }
    };

    public static ThemeDef Find(string name)
    {
        foreach (var t in All) if (string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) return t;
        return All[0];
    }

    static Color C(string hex) { return ColorTranslator.FromHtml(hex); }

    public static void Apply(string name, string accent)
    {
        var t = Find(name);
        Name = t.Name; Light = t.Light;
        Bar = C(t.Bar); Pill = C(t.Pill); Surface = C(t.Surface); Line = C(t.Line); Sel = C(t.Sel);
        Text = C(t.Text); Muted = C(t.Muted); Accent = C(t.Accent); Accent2 = C(t.Accent2); OnAccent = C(t.OnAccent);
        Bg1 = C(t.Bg1); Bg2 = C(t.Bg2); Dot = C(t.Dot); Inactive = Line;
        Warn = t.Light ? C("#b45309") : C("#e0af68");
        if (!string.IsNullOrEmpty(accent) && accent.StartsWith("#") && accent.Length == 7)
            try { Accent = C(accent); } catch { }
    }
}

// ---------------- Win32 ----------------
[StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
[StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }

[StructLayout(LayoutKind.Sequential)]
struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }

[StructLayout(LayoutKind.Sequential)]
struct MEMORYSTATUSEX
{
    public uint dwLength, dwMemoryLoad;
    public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
}

[StructLayout(LayoutKind.Sequential)]
struct DWM_THUMBNAIL_PROPERTIES
{
    public int dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity;
    [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
    [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

static class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint action, uint p, string v, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr hmod, WinEventProc cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLENDFUNCTION blend, int flags);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern int AddFontResourceEx(string file, uint fl, IntPtr res);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES p);
    [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE s);
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    // Windows a veces impide traer una ventana al frente; uniéndose un instante al hilo activo sí se permite.
    public static void ForceForeground(IntPtr h)
    {
        if (GetForegroundWindow() == h) return;
        uint pid, fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out pid), me = GetCurrentThreadId();
        bool attached = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
        BringWindowToTop(h); SetForegroundWindow(h);
        if (attached) AttachThreadInput(me, fgThread, false);
    }

    public static string Title(IntPtr h)
    {
        int n = GetWindowTextLength(h); if (n <= 0) return "";
        var sb = new StringBuilder(n + 1); GetWindowText(h, sb, n + 1); return sb.ToString();
    }

    public static string Class(IntPtr h) { var sb = new StringBuilder(128); GetClassName(h, sb, 128); return sb.ToString(); }

    public static void Border(IntPtr h, int colorref) { DwmSetWindowAttribute(h, 34, ref colorref, 4); }
    public static int ColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }
    public static void Corners(IntPtr h, int pref) { DwmSetWindowAttribute(h, 33, ref pref, 4); }

    // Rectángulo visible de la ventana (sin el borde invisible que añade Windows 10/11).
    public static Rectangle Frame(IntPtr h)
    {
        RECT r;
        if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) GetWindowRect(h, out r);
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    public static IntPtr RootAt(Point p)
    {
        var pt = new POINT { X = p.X, Y = p.Y };
        return GetAncestor(WindowFromPoint(pt), 2);
    }

    // Pinta una ventana "layered" con transparencia por píxel (bordes suaves).
    public static void PaintLayered(IntPtr hwnd, Bitmap bmp, Point pos)
    {
        IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hb);
        try
        {
            var size = new SIZE { cx = bmp.Width, cy = bmp.Height }; var src = new POINT(); var dst = new POINT { X = pos.X, Y = pos.Y };
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(hwnd, screen, ref dst, ref size, mem, ref src, 0, ref bf, 2);
        }
        finally { SelectObject(mem, old); DeleteObject(hb); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen); }
    }
}

// ---------------- Registro de errores ----------------
static class Log
{
    static readonly object gate = new object();
    public static string FilePath { get { return Path.Combine(Config.Dir, "registro.log"); } }

    public static void Write(string msg)
    {
        try
        {
            lock (gate)
            {
                var f = new FileInfo(FilePath);
                if (f.Exists && f.Length > 512 * 1024) File.Delete(FilePath);
                File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
        }
        catch { }
    }

    public static void Error(string where, Exception e) { Write("ERROR en " + where + ": " + e.GetType().Name + ": " + e.Message + Environment.NewLine + e.StackTrace); }
}

// ---------------- Acciones (se pueden asignar a atajos o lanzar con --accion) ----------------
static class Actions
{
    public static readonly string[] Names = Build();

    static string[] Build()
    {
        var l = new List<string>
        {
            "lanzador", "terminal", "terminal_admin", "cerrar", "flotante", "pantalla_completa", "fijar", "mosaico", "principal",
            "foco_izquierda", "foco_abajo", "foco_arriba", "foco_derecha",
            "mover_izquierda", "mover_abajo", "mover_arriba", "mover_derecha",
            "ensanchar", "estrechar", "diseno_siguiente", "escritorio_siguiente", "escritorio_anterior",
            "cajon", "al_cajon", "vista_general", "atajos", "menu_wifi", "menu_volumen", "menu_bateria",
            "menu_calendario", "menu_bluetooth", "panel_rapido", "ajustes", "captura", "bloquear", "recargar",
            "ventanas", "portapapeles", "emoji", "archivos", "vol_mas", "vol_menos", "vol_mute", "tema_siguiente", "cerrar_paneles", "salir", "sesion"
        };
        for (int i = 1; i <= 9; i++) { l.Add("escritorio_" + i); l.Add("mover_a_" + i); }
        return l.ToArray();
    }

    public static int IndexOf(string name) { return Array.IndexOf(Names, name); }
}

// ---------------- Atajos de teclado (atajos.ini) ----------------
class Binding { public bool Win, Alt, AltLeft, AltRight, Ctrl, Shift; public int Vk; public string Action; }

static class KeyBinds
{
    public static string FilePath { get { return Path.Combine(Config.Dir, "atajos.ini"); } }
    public static volatile List<Binding> List = new List<Binding>();
    public static volatile string SuperAlone = "lanzador";
    public static List<string> Errors = new List<string>();

    static readonly Dictionary<string, int> Keys = BuildKeys();

    static Dictionary<string, int> BuildKeys()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (char c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (char c = '0'; c <= '9'; c++) d[c.ToString()] = c;
        for (int i = 1; i <= 12; i++) d["F" + i] = 0x6F + i;
        string[][] named =
        {
            new[] { "Intro", "13" }, new[] { "Enter", "13" }, new[] { "Return", "13" }, new[] { "Espacio", "32" }, new[] { "Space", "32" },
            new[] { "Tab", "9" }, new[] { "Esc", "27" }, new[] { "Escape", "27" }, new[] { "Retroceso", "8" }, new[] { "Backspace", "8" },
            new[] { "Izquierda", "37" }, new[] { "Left", "37" }, new[] { "Arriba", "38" }, new[] { "Up", "38" },
            new[] { "Derecha", "39" }, new[] { "Right", "39" }, new[] { "Abajo", "40" }, new[] { "Down", "40" },
            new[] { "Mas", "187" }, new[] { "Más", "187" }, new[] { "Plus", "187" }, new[] { "Menos", "189" }, new[] { "Minus", "189" },
            new[] { "Coma", "188" }, new[] { "Comma", "188" }, new[] { "Punto", "190" }, new[] { "Period", "190" },
            new[] { "Inicio", "36" }, new[] { "Home", "36" }, new[] { "Fin", "35" }, new[] { "End", "35" },
            new[] { "Supr", "46" }, new[] { "Delete", "46" }, new[] { "ImpPant", "44" }, new[] { "PrintScreen", "44" },
            new[] { "RePag", "33" }, new[] { "PageUp", "33" }, new[] { "AvPag", "34" }, new[] { "PageDown", "34" }
        };
        foreach (var n in named) d[n[0]] = int.Parse(n[1]);
        return d;
    }

    static readonly string[] Defaults =
    {
        "# Atajos de Mosaico. Formato:  combinación = acción",
        "# Modificadores: Super (tecla Windows), Alt, AltIzq (Alt izquierdo), AltDer (Alt derecho), Ctrl, Mayus (Shift). Ejemplo: Super+Mayus+1 = mover_a_1",
        "# 'Super = acción' asigna la tecla Windows pulsada sola. Déjalo vacío para que abra el menú Inicio.",
        "# Lista de acciones: ver README. Los cambios se aplican al guardar el archivo.",
        "Super = lanzador",
        "Super+Intro = terminal",
        "Super+Q = cerrar",
        "Super+V = flotante",
        "Super+F = pantalla_completa",
        "Super+P = fijar",
        "Super+T = mosaico",
        "Super+M = principal",
        "Super+Izquierda = foco_izquierda", "Super+Abajo = foco_abajo", "Super+Arriba = foco_arriba", "Super+Derecha = foco_derecha",
        "Super+H = foco_izquierda", "Super+J = foco_abajo", "Super+K = foco_arriba",
        "Super+Mayus+Izquierda = mover_izquierda", "Super+Mayus+Abajo = mover_abajo", "Super+Mayus+Arriba = mover_arriba", "Super+Mayus+Derecha = mover_derecha",
        "Super+Mas = ensanchar", "Super+Menos = estrechar",
        "Super+Mayus+Espacio = diseno_siguiente",
        "Super+Tab = vista_general",
        "Super+Ctrl+Derecha = escritorio_siguiente", "Super+Ctrl+Izquierda = escritorio_anterior",
        "Super+S = cajon", "Super+Alt+S = al_cajon",
        "Super+A = panel_rapido", "Super+C = menu_calendario", "Super+W = menu_wifi",
        "Super+Coma = ajustes", "Super+F1 = atajos",
        "Super+Punto = emoji", "Super+Mayus+V = portapapeles", "Super+E = archivos", "Super+Ctrl+Tab = ventanas",
        "Super+1 = escritorio_1", "Super+2 = escritorio_2", "Super+3 = escritorio_3", "Super+4 = escritorio_4", "Super+5 = escritorio_5",
        "Super+6 = escritorio_6", "Super+7 = escritorio_7", "Super+8 = escritorio_8", "Super+9 = escritorio_9",
        "Super+Mayus+1 = mover_a_1", "Super+Mayus+2 = mover_a_2", "Super+Mayus+3 = mover_a_3", "Super+Mayus+4 = mover_a_4", "Super+Mayus+5 = mover_a_5",
        "Super+Mayus+6 = mover_a_6", "Super+Mayus+7 = mover_a_7", "Super+Mayus+8 = mover_a_8", "Super+Mayus+9 = mover_a_9",
        "AltIzq+Espacio = lanzador",
        "Super+Mayus+Intro = sesion"
    };

    public static void EnsureFile()
    {
        try { if (!File.Exists(FilePath)) File.WriteAllLines(FilePath, Defaults, Encoding.UTF8); } catch (Exception e) { Log.Error("atajos", e); }
    }

    public static bool Parse(string combo, out Binding b)
    {
        b = new Binding();
        var parts = combo.Split('+').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (combo.Trim().EndsWith("++")) parts.Add("Mas");
        if (parts.Count == 0) return false;
        for (int i = 0; i < parts.Count - 1; i++)
        {
            string m = parts[i].ToLowerInvariant();
            if (m == "super" || m == "win") b.Win = true;
            else if (m == "alt") b.Alt = true;
            else if (m == "altizq" || m == "altizquierdo" || m == "lalt") { b.Alt = true; b.AltLeft = true; }
            else if (m == "altder" || m == "altderecho" || m == "ralt" || m == "altgr") { b.Alt = true; b.AltRight = true; }
            else if (m == "ctrl" || m == "control") b.Ctrl = true;
            else if (m == "mayus" || m == "mayús" || m == "shift") b.Shift = true;
            else return false;
        }
        int vk;
        if (!Keys.TryGetValue(parts[parts.Count - 1], out vk)) return false;
        b.Vk = vk;
        return true;
    }

    public static string Describe(Binding b)
    {
        var s = new List<string>();
        if (b.Win) s.Add("Super"); if (b.Ctrl) s.Add("Ctrl");
        if (b.Alt) s.Add(b.AltLeft ? "AltIzq" : b.AltRight ? "AltDer" : "Alt");
        if (b.Shift) s.Add(L.T("Mayús", "Shift"));
        string key = null;
        foreach (var kv in Keys) if (kv.Value == b.Vk) { key = kv.Key; break; }
        if (b.Vk == 13) key = L.T("Intro", "Enter"); else if (b.Vk == 32) key = L.T("Espacio", "Space");
        else if (b.Vk == 37) key = "←"; else if (b.Vk == 38) key = "↑"; else if (b.Vk == 39) key = "→"; else if (b.Vk == 40) key = "↓";
        else if (b.Vk == 187) key = "+"; else if (b.Vk == 189) key = "-"; else if (b.Vk == 188) key = ","; else if (b.Vk == 190) key = ".";
        s.Add(key ?? ("#" + b.Vk));
        return string.Join(" + ", s.ToArray());
    }

    public static void Load()
    {
        var list = new List<Binding>(); var errs = new List<string>(); string alone = null;
        try
        {
            EnsureFile();
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                string line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.LastIndexOf('='); if (eq <= 0) { errs.Add(line); continue; }
                string combo = line.Substring(0, eq).Trim(), action = line.Substring(eq + 1).Trim();
                if (Actions.IndexOf(action) < 0 && action.Length > 0) { errs.Add(line); continue; }
                if (combo.Equals("Super", StringComparison.OrdinalIgnoreCase) || combo.Equals("Win", StringComparison.OrdinalIgnoreCase)) { alone = action.Length > 0 ? action : null; continue; }
                Binding b;
                if (!Parse(combo, out b)) { errs.Add(line); continue; }
                b.Action = action; list.Add(b);
            }
        }
        catch (Exception e) { Log.Error("leer atajos", e); }
        List = list; SuperAlone = alone; Errors = errs;
        if (errs.Count > 0) Log.Write("Atajos no válidos: " + string.Join(" | ", errs.ToArray()));
    }

    static bool Match(Binding b, bool win, bool alt, bool altLeft, bool altRight, bool ctrl, bool shift, int vk)
    {
        return b.Vk == vk && b.Win == win && b.Alt == alt && b.Ctrl == ctrl && b.Shift == shift
            && (!b.AltLeft || altLeft) && (!b.AltRight || altRight);
    }

    public static Binding Find(bool win, bool alt, bool altLeft, bool altRight, bool ctrl, bool shift, int vk)
    {
        var l = List;
        foreach (var b in l) if (Match(b, win, alt, altLeft, altRight, ctrl, shift, vk)) return b;
        if (vk == 0x6B || vk == 0x6D)   // + y - del teclado numérico
            foreach (var b in l) if (Match(b, win, alt, altLeft, altRight, ctrl, shift, vk == 0x6B ? 187 : 189)) return b;
        return null;
    }

    public static List<Binding> For(string action) { return List.Where(b => b.Action == action).ToList(); }
}

// Gancho de teclado global en su propio hilo: así un bloqueo de la interfaz nunca congela el teclado.
static class KeyHook
{
    delegate IntPtr LLProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct KBD { public uint vk, scan, flags, time; public IntPtr extra; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LLProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

    static LLProc proc; static IntPtr hook; static Thread thread; static ApplicationContext ctx;
    static bool winDown, winUsed, winSwallowed;
    static int consumedVk; // tecla de un atajo ya consumido: también se traga su liberación
    public static Action<string> OnAction;
    public static Control Invoker;
    public static volatile bool VolumeKeys;
    public static volatile bool Estricto;   // modo sesión: el teclado no llega al shell de Windows
    static bool altTabFired;
    static int firedVk;   // tecla de un atajo ya lanzado: sus repeticiones (tecla mantenida) no lo relanzan

    public enum Regla { Pasar, Tragar, Ventanas, Panico }

    // Qué hacer con una tecla que no es un atajo de Mosaico. Pura, para poder probarla.
    // Nunca se bloquean Ctrl+Alt+Supr (no se puede), Win+L ni Ctrl+Mayús+Esc.
    public static Regla Decidir(bool estricto, bool win, bool alt, bool ctrl, bool shift, int vk)
    {
        if (vk == 0x7B && ctrl && alt && shift && !win) return Regla.Panico;      // Ctrl+Alt+Mayús+F12, siempre
        if (!estricto) return Regla.Pasar;
        if (win) return vk == 0x4C ? Regla.Pasar : Regla.Tragar;                // Win+cualquier cosa, menos Win+L
        if (vk == 0x09 && alt && !ctrl) return Regla.Ventanas;                   // Alt+Tab → selector de Mosaico
        if (vk == 0x1B && ctrl && shift) return Regla.Pasar;                     // Ctrl+Mayús+Esc: Administrador de tareas
        if (vk == 0x1B && (ctrl || alt)) return Regla.Tragar;                    // Ctrl+Esc (Inicio), Alt+Esc
        return Regla.Pasar;
    }

    // El gancho debe responder en milisegundos o Windows lo retira: nada de disco en cada tecla.
    static int diarioTick = int.MinValue; static bool diarioVisto;
    static bool DiarioExiste()
    {
        int now = Environment.TickCount;
        if (unchecked(now - diarioTick) > 2000) { diarioTick = now; try { diarioVisto = DiarioSesion.Existe; } catch { diarioVisto = false; } }
        return diarioVisto;
    }

    // Registro de combinaciones con Super (no de texto): ayuda a ver qué atajo llegó y qué hizo.
    // Se escribe desde el hilo de la interfaz para no frenar el gancho.
    public static volatile bool Diagnosticar = true;
    static void Diagnostico(bool alt, bool ctrl, bool shift, int vk, Binding b)
    {
        if (!Diagnosticar) return;
        try
        {
            var d = new Binding { Win = true, Alt = alt, Ctrl = ctrl, Shift = shift, Vk = vk };
            string que = b != null ? b.Action : (Estricto ? "(sin acción: bloqueada en sesión)" : "(sin acción: pasa a Windows)");
            if (Invoker != null && Invoker.IsHandleCreated)
                Invoker.BeginInvoke(new Action(delegate { Log.Write("Atajo " + KeyBinds.Describe(d) + " → " + que); }));
        }
        catch { }
    }

    // Al soltar Super, Windows debe darla por soltada. Si 300 ms después aún la cree pulsada (y el usuario ya
    // la soltó), las teclas siguientes harían atajos de Windows: se suelta a mano y queda en el registro.
    static System.Windows.Forms.Timer revisarWin;
    static void RevisarWin()
    {
        try
        {
            if (Invoker == null || !Invoker.IsHandleCreated) return;
            Invoker.BeginInvoke(new Action(delegate
            {
                if (revisarWin == null)
                {
                    revisarWin = new System.Windows.Forms.Timer { Interval = 300 };
                    revisarWin.Tick += delegate
                    {
                        revisarWin.Stop();
                        if (winDown) return;
                        foreach (int w in new[] { 0x5B, 0x5C })
                            if (Down(w))
                            {
                                Native.keybd_event((byte)w, (byte)w, 0x0001 | 0x0002, UIntPtr.Zero);   // tecla extendida + soltar
                                Log.Write("Super seguía pulsada para Windows tras soltarla; se suelta (tecla " + w.ToString("X") + ")");
                            }
                    };
                }
                revisarWin.Stop(); revisarWin.Start();
            }));
        }
        catch { }
    }

    // Pánico: restaura desde otro proceso (funciona aunque la interfaz de Mosaico esté colgada).
    static void Panico()
    {
        Estricto = false;
        try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restaurar") { UseShellExecute = true }); } catch { }
        Fire("sesion_panico");
    }

    public static void Start()
    {
        thread = new Thread(delegate ()
        {
            proc = Proc;
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Log.Write("No se pudo instalar el gancho de teclado.");
            // Windows quita el gancho sin avisar si alguna vez tarda demasiado en responder. Se rearma cada 30 s:
            // así los atajos (también el de salir del modo sesión) nunca dejan de funcionar más de 30 s.
            var rearmar = new System.Windows.Forms.Timer { Interval = 30000 };
            rearmar.Tick += delegate
            {
                var nuevo = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
                if (nuevo == IntPtr.Zero) return;
                var viejo = hook; hook = nuevo;
                if (viejo != IntPtr.Zero) UnhookWindowsHookEx(viejo);
            };
            rearmar.Start();
            ctx = new ApplicationContext();
            Application.Run(ctx);
            rearmar.Stop();
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
        });
        thread.IsBackground = true; thread.SetApartmentState(ApartmentState.STA); thread.Start();
    }

    public static void Stop() { try { if (ctx != null) ctx.ExitThread(); } catch { } }

    static void Fire(string action)
    {
        try { if (Invoker != null && Invoker.IsHandleCreated) Invoker.BeginInvoke(new Action(delegate { OnAction(action); })); } catch { }
    }

    static void Mask() { Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero); Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero); }

    static bool Down(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

    static IntPtr Proc(int code, IntPtr w, IntPtr l)
    {
        try
        {
            if (code >= 0)
            {
                var k = (KBD)Marshal.PtrToStructure(l, typeof(KBD));
                int msg = w.ToInt32(), vk = (int)k.vk;
                bool injected = (k.flags & 0x10) != 0, down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
                if (!injected)
                {
                    if (vk == 0x5B || vk == 0x5C)
                    {
                        if (down && !winDown)
                        {
                            winDown = true; winUsed = false; winSwallowed = false; consumedVk = 0;
                            // Marca la tecla Windows como "usada" desde el principio: así Windows no
                            // abre el menú Inicio al soltarla aunque el atajo lo gestione Mosaico.
                            Mask();
                        }
                        else if (up)
                        {
                            winDown = false; firedVk = 0;
                            RevisarWin();
                            bool alone = !winUsed && KeyBinds.SuperAlone != null;
                            if (alone || winSwallowed)
                            {
                                // Evitar el menú Inicio con la tecla "máscara" y dejar pasar el soltar REAL de Win.
                                // Antes se tragaba y se inyectaba uno falso, pero Windows no siempre lo aceptaba
                                // y se quedaba con Win "pulsada": cada tecla siguiente era Win+tecla (Win+X…).
                                Mask();
                                if (alone) Fire(KeyBinds.SuperAlone);
                            }
                        }
                    }
                    else if (up)
                    {
                        if (vk == 0x12 || vk == 0xA4 || vk == 0xA5) altTabFired = false;
                        if (vk == firedVk) firedVk = 0;
                        if (consumedVk != 0 && vk == consumedVk) { consumedVk = 0; return (IntPtr)1; }
                    }
                    else if (down && vk != 0x10 && vk != 0x11 && vk != 0x12 && (vk < 0xA0 || vk > 0xA5))
                    {
                        if (winDown) winUsed = true;
                        if (vk == firedVk) return (IntPtr)1;   // autorrepetición: el atajo ya se lanzó al pulsar
                        bool alt = (k.flags & 0x20) != 0 || Down(0x12), ctrl = Down(0x11), shift = Down(0x10);
                        if (Decidir(false, winDown, alt, ctrl, shift, vk) == Regla.Panico) { consumedVk = vk; Panico(); return (IntPtr)1; }
                        if (VolumeKeys && (vk == 0xAD || vk == 0xAE || vk == 0xAF))
                        { Fire(vk == 0xAD ? "vol_mute" : vk == 0xAE ? "vol_menos" : "vol_mas"); return (IntPtr)1; }
                        // Alt izquierdo = VK_LMENU (0xA4), Alt derecho = VK_RMENU (0xA5).
                        var b = KeyBinds.Find(winDown, Down(0x12), Down(0xA4), Down(0xA5), ctrl, shift, vk);
                        if (winDown) Diagnostico(alt, ctrl, shift, vk, b);
                        if (b != null && b.Action.Length > 0)
                        {
                            if (winDown) { winSwallowed = true; consumedVk = vk; }
                            firedVk = vk;
                            Fire(b.Action);
                            return (IntPtr)1;
                        }
                        // Modo sesión: lo que no es de Mosaico tampoco llega a Windows. Si el diario ya no
                        // existe (el guardián o el pánico restauraron), no se bloquea nada.
                        if (Estricto && DiarioExiste())
                        {
                            var r = Decidir(true, winDown, alt, ctrl, shift, vk);
                            if (r == Regla.Tragar) { if (winDown) winSwallowed = true; consumedVk = vk; return (IntPtr)1; }
                            if (r == Regla.Ventanas) { consumedVk = vk; if (!altTabFired) { altTabFired = true; Fire("ventanas"); } return (IntPtr)1; }
                        }
                    }
                }
            }
        }
        catch { }
        return CallNextHookEx(hook, code, w, l);
    }
}

// ---------------- Arranque ----------------
static class Program
{
    public static readonly uint QuitMsg = Native.RegisterWindowMessage("Mosaico_Salir");
    public static readonly uint ActionMsg = Native.RegisterWindowMessage("Mosaico_Accion");

    static void PostToRunning(uint msg, int arg)
    {
        var self = Process.GetCurrentProcess();
        var pids = new HashSet<uint>(Process.GetProcessesByName(self.ProcessName).Where(p => p.Id != self.Id).Select(p => (uint)p.Id));
        Native.EnumWindows(delegate (IntPtr h, IntPtr l)
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pids.Contains(pid) && Native.Title(h) == "Mosaico") Native.PostMessage(h, msg, new IntPtr(arg), IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }

    [STAThread]
    static int Main(string[] args)
    {
        string a0 = args.Length > 0 ? args[0] : "";
        if (a0 == "--salir") { PostToRunning(QuitMsg, 0); return 0; }
        if (a0 == "--accion" && args.Length > 1)
        {
            int i = Actions.IndexOf(args[1]);
            if (i < 0) return 2;
            PostToRunning(ActionMsg, i); return 0;
        }
        Native.SetProcessDPIAware();
        // Emergencia: deja ventanas y barra de tareas como estaban antes del modo sesión.
        if (a0 == "--restaurar") { DiarioSesion.Restaurar(); return 0; }
        if (a0 == "--guardian") return Guardian.Run(args.Length > 1 ? args[1] : "");
        Config.Load();
        L.En = Config.Language == "en";
        Theme.Apply(Config.ThemeName, Config.Accent);
        if (a0 == "--pruebas") return Tests.Run();
        if (a0 == "--fondo") { Wallpaper.GenerateAll(); return 0; }

        bool created;
        using (var mutex = new Mutex(false, "Mosaico_Barra_Unica"))
        {
            try { created = mutex.WaitOne(a0 == "--reinicio" ? 6000 : 0); } catch (AbandonedMutexException) { created = true; }
            if (!created) return 0;
            Log.Write("Inicio de Mosaico");
            Rules.EnsureFile(); KeyBinds.EnsureFile(); KeyBinds.Load(); Commands.EnsureFile();
            Fonts.Load();
            DiarioSesion.Restaurar();   // una sesión anterior terminó mal: primero dejar todo como estaba
            Workspaces.RecoverHidden();
            Application.EnableVisualStyles();
            Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e)
            { Log.Error("interfaz", e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
            {
                Log.Error("general", e.ExceptionObject as Exception ?? new Exception("desconocido"));
                try { Shell.Cleanup(); } catch { }
            };
            Shell.Start();
            // Arrancar directamente en el modo sesión (no tras un --reinicio, que no viene de iniciar sesión).
            // Se espera un poco para que explorer haya creado la barra de tareas y los iconos.
            // Un instalador puede pedir una vez no entrar solo (archivo "sin-sesion-una-vez" en la carpeta de datos).
            string unaVez = Path.Combine(Config.Dir, "sin-sesion-una-vez");
            bool saltar = File.Exists(unaVez);
            if (saltar) try { File.Delete(unaVez); } catch { }
            if (Config.SessionAtStart && a0 != "--reinicio" && !saltar)
            {
                var t = new System.Windows.Forms.Timer { Interval = 2000 };
                t.Tick += delegate { t.Stop(); t.Dispose(); if (!Sesion.Activa) Shell.RunAction("sesion"); };
                t.Start();
            }
            Application.Run();
            Log.Write("Fin de Mosaico");
        }
        return 0;
    }
}
