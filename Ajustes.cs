// Ajustes persistentes, reglas, fondos, energía, brillo, multimedia, calculadora, unidades,
// notas, portapapeles, comandos propios, exportar/importar y fuentes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// ---------------- Ajustes (ajustes.ini) ----------------
static class Config
{
    // Carpeta de datos (ajustes, atajos, registro, diarios, apps, fuentes). Normalmente la del exe. Si el exe está
    // en Program Files (instalación con permiso de accesibilidad, UIAccess), ahí no se puede escribir: se usa
    // %LOCALAPPDATA%\Mosaico, la misma carpeta de una instalación normal.
    public static readonly string Dir = CarpetaDatos(Path.GetDirectoryName(Application.ExecutablePath));

    public static string CarpetaDatos(string exeDir)
    {
        foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            if (EnCarpeta(exeDir, pf))
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mosaico");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        return exeDir;
    }

    public static bool EnCarpeta(string ruta, string raiz)
    {
        if (string.IsNullOrEmpty(ruta) || string.IsNullOrEmpty(raiz)) return false;
        string r = raiz.TrimEnd('\\') + "\\", p = ruta.TrimEnd('\\') + "\\";
        return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }
    public static string FilePath { get { return Path.Combine(Dir, "ajustes.ini"); } }
    public static DateTime LastSave = DateTime.MinValue;

    public static string Language = "es", ThemeName = "Mosaico", Accent = "";
    public static int Gap = 10, BorderWidth = 2, Corners = 2, Workspaces = 5, Transition = 1, WallpaperStyle = 0;
    public static int BarPosition = 0, BarTransparency = 0, DimAmount = 30;
    public static double Ratio = 0.5;
    public static int[] Layouts = new int[10];
    public static bool AutoTile = true, HideTaskbar = true, HideOnFullscreen = true, SmartGaps = true, Animations = true;
    public static bool DimInactive = false, WallpaperPerWs = false, LockScreen = false, BarFloating = false, BarAutoHide = false;
    public static bool Sparklines = true, VolumeOsd = true, Osd = true;
    public static string WsNames = "";
    public static bool SessionAtStart = false;   // entrar en el modo sesión nada más arrancar Mosaico
    public static bool Notifications = true;     // mostrar las notificaciones de Windows con el estilo de Mosaico
    public static int NotifSeconds = 6;
    // Gestos de 3 dedos en el panel táctil (acciones como las de atajos.ini)
    public static bool Gestures = true;
    public static string GestureLeft = "escritorio_siguiente", GestureRight = "escritorio_anterior", GestureUp = "vista_general", GestureDown = "cajon";
    public static string Terminal = "";   // ruta de la terminal; vacío = Windows Terminal o PowerShell
    public static string ExpandirRuta(string p) { return Environment.ExpandEnvironmentVariables((p ?? "").Trim().Trim('"')); }
    public static string ModulesLeft = "logo,escritorios,diseno,apps,titulo";
    public static string ModulesCenter = "reloj";
    public static string ModulesRight = "musica,cpu,ram,red,bluetooth,teclado,bateria,volumen,panel,energia";

    public static readonly string[] AllModules = { "logo", "escritorios", "diseno", "apps", "titulo", "reloj", "musica", "cpu", "ram", "disco", "velocidad", "red", "bluetooth", "teclado", "bateria", "volumen", "panel", "energia", "bandeja" };
    public static readonly string[] LayoutNamesEs = { "Principal", "Columnas", "Monóculo", "Rejilla", "Espiral", "Centrado", "Filas" };
    public static readonly string[] LayoutNamesEn = { "Master", "Columns", "Monocle", "Grid", "Spiral", "Centered", "Rows" };
    public static string LayoutName(int i) { return L.En ? LayoutNamesEn[i] : LayoutNamesEs[i]; }
    public const int LayoutCount = 7;

    public static int LayoutFor(int ws) { return Layouts[Math.Max(1, Math.Min(9, ws))]; }
    public static void SetLayout(int ws, int v) { Layouts[Math.Max(1, Math.Min(9, ws))] = ((v % LayoutCount) + LayoutCount) % LayoutCount; }

    public static string WsName(int n)
    {
        var parts = WsNames.Split(',');
        return n - 1 < parts.Length && parts[n - 1].Trim().Length > 0 ? parts[n - 1].Trim() : n.ToString();
    }

    static bool B(string v) { return v == "1" || v.Equals("si", StringComparison.OrdinalIgnoreCase) || v.Equals("true", StringComparison.OrdinalIgnoreCase); }
    static int I(string v, int min, int max, int def) { int n; return int.TryParse(v, out n) ? Math.Max(min, Math.Min(max, n)) : def; }

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            string oldColor = null; bool hasTheme = false;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                int i = line.IndexOf('='); if (i <= 0 || line.TrimStart().StartsWith("#")) continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                double d;
                switch (k)
                {
                    case "idioma": Language = v == "en" ? "en" : "es"; break;
                    case "tema": ThemeName = Theme.Find(v).Name; hasTheme = true; break;
                    case "acento": Accent = v.StartsWith("#") && v.Length == 7 ? v : ""; break;
                    case "color": oldColor = v; break;
                    case "separacion": Gap = I(v, 0, 40, 10); break;
                    case "principal": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) Ratio = Math.Max(0.25, Math.Min(0.8, d)); break;
                    case "diseno": { int n = I(v, 0, LayoutCount - 1, 0); for (int w = 1; w <= 9; w++) Layouts[w] = n; } break;
                    case "disenos": { var p = v.Split(','); for (int w = 1; w <= 9 && w - 1 < p.Length; w++) Layouts[w] = I(p[w - 1], 0, LayoutCount - 1, 0); } break;
                    case "mosaico_auto": AutoTile = B(v); break;
                    case "ocultar_barra_windows": HideTaskbar = B(v); break;
                    case "ocultar_en_pantalla_completa": HideOnFullscreen = B(v); break;
                    case "separacion_inteligente": SmartGaps = B(v); break;
                    case "animaciones": Animations = B(v); break;
                    case "atenuar_inactivas": DimInactive = B(v); break;
                    case "atenuacion": DimAmount = I(v, 5, 70, 30); break;
                    case "grosor_borde": BorderWidth = I(v, 1, 4, 2); break;
                    case "esquinas": Corners = I(v, 0, 3, 2); break;
                    case "escritorios": Workspaces = I(v, 1, 9, 5); break;
                    case "nombres_escritorios": WsNames = v; break;
                    case "terminal": Terminal = v; break;
                    case "sesion_al_iniciar": SessionAtStart = B(v); break;
                    case "notificaciones": Notifications = B(v); break;
                    case "notif_segundos": NotifSeconds = I(v, 2, 30, 6); break;
                    case "gestos": Gestures = B(v); break;
                    case "gesto_izquierda": GestureLeft = v; break;
                    case "gesto_derecha": GestureRight = v; break;
                    case "gesto_arriba": GestureUp = v; break;
                    case "gesto_abajo": GestureDown = v; break;
                    case "transicion": Transition = I(v, 0, 2, 1); break;
                    case "estilo_fondo": WallpaperStyle = I(v, 0, Wallpaper.StyleCount - 1, 0); break;
                    case "fondo_por_escritorio": WallpaperPerWs = B(v); break;
                    case "fondo_bloqueo": LockScreen = B(v); break;
                    case "barra_posicion": BarPosition = v == "abajo" || v == "1" ? 1 : 0; break;
                    case "barra_flotante": BarFloating = B(v); break;
                    case "barra_autoocultar": BarAutoHide = B(v); break;
                    case "barra_transparencia": BarTransparency = I(v, 0, 40, 0); break;
                    case "graficas": Sparklines = B(v); break;
                    case "osd_volumen": VolumeOsd = B(v); break;
                    case "avisos": Osd = B(v); break;
                    case "modulos_izquierda": ModulesLeft = v; break;
                    case "modulos_centro": ModulesCenter = v; break;
                    case "modulos_derecha": ModulesRight = v; break;
                }
            }
            if (!hasTheme && oldColor != null && !oldColor.Equals("#1dd3a0", StringComparison.OrdinalIgnoreCase)) Accent = oldColor;
        }
        catch (Exception e) { Log.Error("leer ajustes", e); }
    }

    public static void Save()
    {
        try
        {
            LastSave = DateTime.Now;
            File.WriteAllLines(FilePath, new[]
            {
                "# Ajustes de Mosaico. Se aplican al guardar el archivo.",
                "idioma=" + Language,
                "tema=" + ThemeName,
                "acento=" + Accent,
                "separacion=" + Gap,
                "principal=" + Ratio.ToString("0.00", CultureInfo.InvariantCulture),
                "disenos=" + string.Join(",", Enumerable.Range(1, 9).Select(w => Layouts[w].ToString()).ToArray()),
                "mosaico_auto=" + (AutoTile ? 1 : 0),
                "separacion_inteligente=" + (SmartGaps ? 1 : 0),
                "animaciones=" + (Animations ? 1 : 0),
                "atenuar_inactivas=" + (DimInactive ? 1 : 0),
                "atenuacion=" + DimAmount,
                "grosor_borde=" + BorderWidth,
                "esquinas=" + Corners,
                "escritorios=" + Workspaces,
                "nombres_escritorios=" + WsNames,
                "terminal=" + Terminal,
                "sesion_al_iniciar=" + (SessionAtStart ? 1 : 0),
                "notificaciones=" + (Notifications ? 1 : 0),
                "notif_segundos=" + NotifSeconds,
                "gestos=" + (Gestures ? 1 : 0),
                "gesto_izquierda=" + GestureLeft,
                "gesto_derecha=" + GestureRight,
                "gesto_arriba=" + GestureUp,
                "gesto_abajo=" + GestureDown,
                "transicion=" + Transition,
                "estilo_fondo=" + WallpaperStyle,
                "fondo_por_escritorio=" + (WallpaperPerWs ? 1 : 0),
                "fondo_bloqueo=" + (LockScreen ? 1 : 0),
                "ocultar_barra_windows=" + (HideTaskbar ? 1 : 0),
                "ocultar_en_pantalla_completa=" + (HideOnFullscreen ? 1 : 0),
                "barra_posicion=" + (BarPosition == 1 ? "abajo" : "arriba"),
                "barra_flotante=" + (BarFloating ? 1 : 0),
                "barra_autoocultar=" + (BarAutoHide ? 1 : 0),
                "barra_transparencia=" + BarTransparency,
                "graficas=" + (Sparklines ? 1 : 0),
                "osd_volumen=" + (VolumeOsd ? 1 : 0),
                "avisos=" + (Osd ? 1 : 0),
                "modulos_izquierda=" + ModulesLeft,
                "modulos_centro=" + ModulesCenter,
                "modulos_derecha=" + ModulesRight
            }, Encoding.UTF8);
        }
        catch (Exception e) { Log.Error("guardar ajustes", e); }
    }

    public static bool HasModule(string m)
    {
        return (ModulesLeft + "," + ModulesCenter + "," + ModulesRight).Split(',').Any(x => x.Trim() == m);
    }

    public static void ToggleModule(string m)
    {
        if (HasModule(m))
        {
            Func<string, string> rm = s => string.Join(",", s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0 && x != m).ToArray());
            ModulesLeft = rm(ModulesLeft); ModulesCenter = rm(ModulesCenter); ModulesRight = rm(ModulesRight);
        }
        else
        {
            var left = new[] { "logo", "escritorios", "diseno", "apps", "titulo" };
            if (left.Contains(m)) ModulesLeft = Order(ModulesLeft + "," + m, left);
            else if (m == "reloj") ModulesCenter = "reloj";
            else ModulesRight = Order(ModulesRight + "," + m, new[] { "musica", "cpu", "ram", "disco", "velocidad", "bandeja", "red", "bluetooth", "teclado", "bateria", "volumen", "panel", "energia" });
        }
    }

    static string Order(string list, string[] canon)
    {
        var have = list.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        return string.Join(",", canon.Where(have.Contains).ToArray());
    }
}

// ---------------- Reglas por aplicación (reglas.txt) ----------------
static class Rules
{
    public static string FilePath { get { return Path.Combine(Config.Dir, "reglas.txt"); } }
    static DateTime loaded = DateTime.MinValue;
    static List<string> floatProcs = new List<string>(), floatTitles = new List<string>();
    static List<KeyValuePair<int, string>> wsRules = new List<KeyValuePair<int, string>>();
    static readonly Dictionary<uint, string> procCache = new Dictionary<uint, string>();

    public static void EnsureFile()
    {
        try
        {
            if (File.Exists(FilePath)) return;
            File.WriteAllLines(FilePath, new[]
            {
                "# Reglas de Mosaico. Una por línea.",
                "#   proceso            -> la app siempre flota (fuera del mosaico). Nombre del proceso sin .exe",
                "#   titulo:texto       -> flota cualquier ventana cuyo título contenga ese texto",
                "#   3: proceso         -> la app se abre siempre en el escritorio 3 (también 3: titulo:texto)",
                "# Las ventanas que no se pueden redimensionar (diálogos, muchos juegos) ya flotan solas.",
                "CalculatorApp", "Calculator", "steam", "vlc", "mspaint",
                "titulo:Imagen con imagen", "titulo:Picture in picture", "titulo:Picture-in-Picture",
                "# Ejemplos de escritorio (quita la # para usarlos):",
                "# 2: brave", "# 4: titulo:WhatsApp"
            }, Encoding.UTF8);
        }
        catch { }
    }

    public static void Parse(IEnumerable<string> lines, List<string> fp, List<string> ft, List<KeyValuePair<int, string>> ws)
    {
        foreach (var raw in lines)
        {
            string l = raw.Trim(); if (l.Length == 0 || l.StartsWith("#")) continue;
            var m = Regex.Match(l, @"^([1-9])\s*:\s*(.+)$");
            if (m.Success) { ws.Add(new KeyValuePair<int, string>(int.Parse(m.Groups[1].Value), Norm(m.Groups[2].Value))); continue; }
            if (l.StartsWith("titulo:", StringComparison.OrdinalIgnoreCase)) ft.Add(l.Substring(7).Trim().ToLowerInvariant());
            else fp.Add(Norm(l));
        }
    }

    static string Norm(string s)
    {
        s = s.Trim();
        if (s.StartsWith("titulo:", StringComparison.OrdinalIgnoreCase)) return "titulo:" + s.Substring(7).Trim().ToLowerInvariant();
        return (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s).ToLowerInvariant();
    }

    static void Reload()
    {
        try
        {
            var t = File.GetLastWriteTimeUtc(FilePath);
            if (t == loaded) return;
            loaded = t;
            var fp = new List<string>(); var ft = new List<string>(); var ws = new List<KeyValuePair<int, string>>();
            Parse(File.ReadAllLines(FilePath), fp, ft, ws);
            floatProcs = fp; floatTitles = ft; wsRules = ws;
        }
        catch { }
    }

    public static string ProcessName(IntPtr h)
    {
        uint pid; Native.GetWindowThreadProcessId(h, out pid);
        string n;
        lock (procCache)
        {
            if (procCache.TryGetValue(pid, out n)) return n;
            try { n = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); } catch { n = ""; }
            procCache[pid] = n; return n;
        }
    }

    static bool Matches(string rule, string proc, string title)
    {
        if (rule.StartsWith("titulo:")) { string s = rule.Substring(7); return s.Length > 0 && title.Contains(s); }
        return rule == proc;
    }

    public static bool ShouldFloat(IntPtr h)
    {
        if ((Native.GetWindowLong(h, -16) & 0x40000) == 0) return true;      // no redimensionable
        Reload();
        string p = ProcessName(h), t = Native.Title(h).ToLowerInvariant();
        if (floatProcs.Contains(p)) return true;
        foreach (var s in floatTitles) if (s.Length > 0 && t.Contains(s)) return true;
        return false;
    }

    public static bool IsRuleFloat(IntPtr h)
    {
        Reload();
        string p = ProcessName(h), t = Native.Title(h).ToLowerInvariant();
        return floatProcs.Contains(p) || floatTitles.Any(s => s.Length > 0 && t.Contains(s));
    }

    public static int WorkspaceFor(IntPtr h)
    {
        Reload();
        string p = ProcessName(h), t = Native.Title(h).ToLowerInvariant();
        foreach (var r in wsRules) if (Matches(r.Value, p, t)) return r.Key;
        return 0;
    }
}

// ---------------- Fondos de pantalla generados ----------------
static class Wallpaper
{
    public const int StyleCount = 5;
    public static string StyleName(int i)
    {
        string[] es = { "Arcos", "Rejilla", "Ondas", "Degradado", "Puntos" }, en = { "Arcs", "Grid", "Waves", "Gradient", "Dots" };
        return L.En ? en[i] : es[i];
    }

    public static string PathFor(int ws) { return Path.Combine(Config.Dir, Config.WallpaperPerWs && ws > 0 ? "fondo_" + ws + ".png" : "fondo.png"); }
    public static string FilePath { get { return Path.Combine(Config.Dir, "fondo.png"); } }

    public static void GenerateAll()
    {
        Generate(FilePath, Config.WallpaperStyle);
        if (Config.WallpaperPerWs)
            for (int w = 1; w <= Config.Workspaces; w++) Generate(PathFor(w), (Config.WallpaperStyle + w - 1) % StyleCount);
    }

    public static void Generate(string path, int style)
    {
        var b = Screen.PrimaryScreen.Bounds; int W = b.Width, H = b.Height; float k = H / 1080f;
        Color acc = Theme.Accent, acc2 = Theme.Accent2;
        using (var bmp = new Bitmap(W, H))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, W, H);
            using (var bg = new LinearGradientBrush(new Rectangle(-2, -2, W + 4, H + 4), Theme.Bg1, Theme.Bg2, 90f)) g.FillRectangle(bg, rect);
            float cx = W * 0.70f, cy = H * 0.60f;
            if (style == 0 || style == 4)
                using (var dot = new SolidBrush(Theme.Dot))
                {
                    int step = (int)((style == 4 ? 36 : 48) * k); float ds = (style == 4 ? 2.6f : 2f) * k;
                    for (int y = step; y < H; y += step) for (int x = step; x < W; x += step) g.FillEllipse(dot, x, y, ds, ds);
                }
            if (style == 1)
                using (var pen = new Pen(Theme.Dot, Math.Max(1f, k)))
                {
                    int step = (int)(64 * k);
                    for (int x = step; x < W; x += step) g.DrawLine(pen, x, 0, x, H);
                    for (int y = step; y < H; y += step) g.DrawLine(pen, 0, y, W, y);
                }
            Glow(g, cx, cy, H * 0.55f, acc, 30);
            if (style == 3) { Glow(g, W * 0.2f, H * 0.25f, H * 0.6f, acc2, 26); Glow(g, W * 0.85f, H * 0.85f, H * 0.5f, acc, 34); }
            if (style == 0)
            {
                int[][] arcs = { new[] { 120, 200, 250, 170 }, new[] { 185, 230, 200, 110 }, new[] { 250, 160, 230, 60 }, new[] { 315, 250, 150, 35 } };
                foreach (var a in arcs)
                {
                    float r = a[0] * k;
                    using (var pen = new Pen(Color.FromArgb(a[3], acc), 2.2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, a[1], a[2]);
                }
            }
            if (style == 2)
                for (int i = 0; i < 7; i++)
                {
                    var pts = new List<PointF>();
                    float baseY = H * (0.45f + i * 0.06f), amp = (30 + i * 8) * k, ph = i * 0.6f;
                    for (int x = 0; x <= W; x += 8) pts.Add(new PointF(x, baseY + (float)Math.Sin(x / (220f * k) + ph) * amp));
                    using (var pen = new Pen(Color.FromArgb(150 - i * 18, i % 2 == 0 ? acc : acc2), 2f * k)) g.DrawLines(pen, pts.ToArray());
                }
            if (style == 1)
                using (var pen = new Pen(Color.FromArgb(160, acc), 2f * k))
                {
                    float s = 64 * k; float gx = (float)Math.Round(cx / s) * s, gy = (float)Math.Round(cy / s) * s;
                    g.DrawRectangle(pen, gx - s, gy - s, 2 * s, 2 * s);
                    using (var p2 = new Pen(Color.FromArgb(70, acc2), 2f * k)) g.DrawRectangle(p2, gx, gy - 2 * s, 2 * s, s);
                }
            float rr = 18 * k;
            using (var lp = new Pen(Color.FromArgb(220, acc), 2.6f * k))
                g.DrawPolygon(lp, new[] { new PointF(cx, cy - rr), new PointF(cx + rr, cy), new PointF(cx, cy + rr), new PointF(cx - rr, cy) });
            using (var br = new SolidBrush(Color.FromArgb(220, acc))) g.FillEllipse(br, cx - 4 * k, cy - 4 * k, 8 * k, 8 * k);
            using (var f = new Font("Consolas", 13 * k, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Theme.Light ? Color.FromArgb(90, Theme.Text) : Color.FromArgb(60, Theme.Text)))
                g.DrawString("windarchy", f, br, 40 * k, H - 40 * k);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    static void Glow(Graphics g, float cx, float cy, float R, Color c, int alpha)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(cx - R, cy - R, 2 * R, 2 * R);
            using (var glow = new PathGradientBrush(path) { CenterColor = Color.FromArgb(alpha, c), SurroundColors = new[] { Color.FromArgb(0, c) } })
                g.FillPath(glow, path);
        }
    }

    public static bool IsOurs()
    {
        string cur = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string ?? "";
        return cur.StartsWith(Config.Dir, StringComparison.OrdinalIgnoreCase);
    }

    // Aplica el fondo y actualiza la caché que algunas instalaciones de Windows no regeneran.
    public static void Apply(int ws)
    {
        try
        {
            string p = PathFor(ws);
            if (!File.Exists(p)) p = FilePath;
            if (!File.Exists(p)) return;
            Native.SystemParametersInfo(0x14, 0, p, 3);
            File.Copy(p, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"), true);
        }
        catch (Exception e) { Log.Error("aplicar fondo", e); }
    }
}

// ---------------- Fuente propia (carpeta "fuentes") ----------------
static class Fonts
{
    static readonly PrivateFontCollection pfc = new PrivateFontCollection();
    static FontFamily mono;
    public static string Name = "Consolas";

    public static void Load()
    {
        try
        {
            string dir = Path.Combine(Config.Dir, "fuentes");
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir).Where(x => x.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)))
                { Native.AddFontResourceEx(f, 0x10, IntPtr.Zero); pfc.AddFontFile(f); }
            mono = pfc.Families.FirstOrDefault(x => x.Name.StartsWith("JetBrains Mono"));
        }
        catch (Exception e) { Log.Error("fuentes", e); }
        if (mono != null) { Name = mono.Name; return; }
        using (var fc = new InstalledFontCollection())
        {
            var names = new HashSet<string>(fc.Families.Select(f => f.Name));
            foreach (var n in new[] { "JetBrains Mono", "Cascadia Mono", "Cascadia Code", "Consolas" })
                if (names.Contains(n)) { Name = n; return; }
        }
    }

    public static Font Make(float size, FontStyle style = FontStyle.Regular)
    {
        if (mono != null) try { return new Font(mono, size, style); } catch { }
        return new Font(Name, size, style);
    }
}

// ---------------- Modo de energía ----------------
static class PowerMode
{
    [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid g);
    public static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
    public static string Name(int i) { return L.En ? new[] { "Efficiency", "Balanced", "Performance" }[i] : new[] { "Eficiencia", "Equilibrado", "Rendimiento" }[i]; }
    public static int Get() { try { Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) return -1; int i = Array.IndexOf(Modes, g); return i < 0 ? 1 : i; } catch { return -1; } }
    public static bool Set(int i) { try { return PowerSetActiveOverlayScheme(Modes[i]) == 0; } catch { return false; } }
}

// ---------------- Brillo (WMI) ----------------
static class Brightness
{
    static int pending = -1, busy;
    public static Action<int> Changed;
    static ManagementEventWatcher watcher;

    public static int Get()
    {
        try
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch { }
        return -1;
    }

    public static void Set(int v)
    {
        pending = Math.Max(0, Math.Min(100, v));
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                int last = -1;
                while (pending != last)
                {
                    last = pending;
                    using (var cls = new ManagementClass(@"root\WMI", "WmiMonitorBrightnessMethods", null))
                        foreach (ManagementObject o in cls.GetInstances()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)last });
                }
            }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); }
        });
    }

    // Avisa cuando el brillo cambia por las teclas del portátil (para el indicador en pantalla).
    public static void Watch()
    {
        try
        {
            watcher = new ManagementEventWatcher(new ManagementScope(@"root\WMI"), new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
            watcher.EventArrived += delegate (object s, EventArrivedEventArgs e)
            { try { if (Changed != null) Changed(Convert.ToInt32(e.NewEvent["Brightness"])); } catch { } };
            watcher.Start();
        }
        catch { }
    }

    public static void StopWatch() { try { if (watcher != null) watcher.Stop(); } catch { } }
}

// ---------------- Teclas multimedia ----------------
static class Media
{
    static void Key(byte vk) { Native.keybd_event(vk, 0, 0, UIntPtr.Zero); Native.keybd_event(vk, 0, 2, UIntPtr.Zero); }
    public static void Previous() { Key(0xB1); }
    public static void PlayPause() { Key(0xB3); }
    public static void Next() { Key(0xB0); }
}

// ---------------- Calculadora ----------------
static class Calc
{
    public static bool LooksLikeMath(string s)
    {
        s = s.Trim(); if (s.Length < 2) return false;
        bool digit = false, op = false;
        foreach (char c in s)
        {
            if (char.IsDigit(c)) digit = true;
            else if ("+-*/^%x×÷()".IndexOf(c) >= 0) op = true;
            else if (c != ' ' && c != '.' && c != ',') return false;
        }
        return digit && op;
    }

    public static bool TryEval(string s, out double v)
    {
        v = 0;
        try
        {
            string e = s.Replace(" ", "").Replace(',', '.').Replace('x', '*').Replace('×', '*').Replace('÷', '/');
            int i = 0; v = Expr(e, ref i);
            return i == e.Length && !double.IsNaN(v) && !double.IsInfinity(v);
        }
        catch { return false; }
    }

    static double Expr(string e, ref int i)
    {
        double v = Term(e, ref i);
        while (i < e.Length && (e[i] == '+' || e[i] == '-')) { char o = e[i++]; double r = Term(e, ref i); v = o == '+' ? v + r : v - r; }
        return v;
    }

    static double Term(string e, ref int i)
    {
        double v = Pow(e, ref i);
        while (i < e.Length && (e[i] == '*' || e[i] == '/')) { char o = e[i++]; double r = Pow(e, ref i); v = o == '*' ? v * r : v / r; }
        return v;
    }

    static double Pow(string e, ref int i)
    {
        double v = Unary(e, ref i);
        if (i < e.Length && e[i] == '^') { i++; v = Math.Pow(v, Pow(e, ref i)); }
        return v;
    }

    static double Unary(string e, ref int i)
    {
        if (i < e.Length && e[i] == '-') { i++; return -Unary(e, ref i); }
        if (i < e.Length && e[i] == '+') { i++; return Unary(e, ref i); }
        double v;
        if (i < e.Length && e[i] == '(') { i++; v = Expr(e, ref i); if (i >= e.Length || e[i] != ')') throw new FormatException(); i++; }
        else
        {
            int st = i;
            while (i < e.Length && (char.IsDigit(e[i]) || e[i] == '.')) i++;
            if (st == i) throw new FormatException();
            v = double.Parse(e.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
        while (i < e.Length && e[i] == '%') { i++; v /= 100; }
        return v;
    }

    public static string Format(double v) { return v.ToString("#,0.##########", L.En ? CultureInfo.InvariantCulture : new CultureInfo("es-ES")); }
}

// ---------------- Conversión de unidades ----------------
static class Units
{
    static readonly Dictionary<string, KeyValuePair<string, double>> table = Build();

    static Dictionary<string, KeyValuePair<string, double>> Build()
    {
        var d = new Dictionary<string, KeyValuePair<string, double>>(StringComparer.OrdinalIgnoreCase);
        Action<string, string, double> add = (k, cat, f) => d[k] = new KeyValuePair<string, double>(cat, f);
        add("mm", "len", 0.001); add("cm", "len", 0.01); add("m", "len", 1); add("km", "len", 1000);
        add("in", "len", 0.0254); add("pulg", "len", 0.0254); add("ft", "len", 0.3048); add("pie", "len", 0.3048); add("pies", "len", 0.3048);
        add("yd", "len", 0.9144); add("mi", "len", 1609.344); add("milla", "len", 1609.344); add("millas", "len", 1609.344);
        add("mg", "mas", 0.001); add("g", "mas", 1); add("kg", "mas", 1000); add("t", "mas", 1e6); add("lb", "mas", 453.59237); add("oz", "mas", 28.349523125);
        add("ml", "vol", 0.001); add("l", "vol", 1); add("gal", "vol", 3.785411784); add("taza", "vol", 0.24); add("tazas", "vol", 0.24);
        add("s", "tie", 1); add("seg", "tie", 1); add("min", "tie", 60); add("h", "tie", 3600); add("dia", "tie", 86400); add("dias", "tie", 86400); add("day", "tie", 86400);
        add("b", "dat", 1); add("kb", "dat", 1024); add("mb", "dat", 1048576); add("gb", "dat", 1073741824); add("tb", "dat", 1099511627776);
        add("kmh", "vel", 1 / 3.6); add("km/h", "vel", 1 / 3.6); add("ms", "vel", 1); add("m/s", "vel", 1); add("mph", "vel", 0.44704);
        add("c", "tem", 0); add("°c", "tem", 0); add("f", "tem", 0); add("°f", "tem", 0); add("k", "tem", 0);
        return d;
    }

    public static bool TryConvert(string q, out string result)
    {
        result = null;
        var m = Regex.Match(q.Trim(), @"^(-?[\d.,]+)\s*([a-zA-Z°/]+)\s+(?:a|en|to|in|->)\s+([a-zA-Z°/]+)$", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        double v;
        if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
        string from = m.Groups[2].Value.ToLowerInvariant(), to = m.Groups[3].Value.ToLowerInvariant();
        KeyValuePair<string, double> a, b;
        if (!table.TryGetValue(from, out a) || !table.TryGetValue(to, out b) || a.Key != b.Key) return false;
        double r;
        if (a.Key == "tem")
        {
            char fu = from.TrimStart('°')[0], tu = to.TrimStart('°')[0];
            double c = fu == 'c' ? v : fu == 'f' ? (v - 32) * 5 / 9 : v - 273.15;
            r = tu == 'c' ? c : tu == 'f' ? c * 9 / 5 + 32 : c + 273.15;
        }
        else r = v * a.Value / b.Value;
        result = Calc.Format(v) + " " + m.Groups[2].Value + " = " + Calc.Format(Math.Round(r, 4)) + " " + m.Groups[3].Value;
        return true;
    }
}

// ---------------- Apps más usadas ----------------
static class Usage
{
    static string FilePath { get { return Path.Combine(Config.Dir, "uso.txt"); } }
    static Dictionary<string, int> counts;

    static void Load()
    {
        if (counts != null) return;
        counts = new Dictionary<string, int>();
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var l in File.ReadAllLines(FilePath))
            {
                int t = l.LastIndexOf('\t'); int n;
                if (t > 0 && int.TryParse(l.Substring(t + 1), out n)) counts[l.Substring(0, t)] = n;
            }
        }
        catch { }
    }

    public static int Count(string name) { Load(); int n; return counts.TryGetValue(name, out n) ? n : 0; }

    public static void Hit(string name)
    {
        Load(); counts[name] = Count(name) + 1;
        try { File.WriteAllLines(FilePath, counts.OrderByDescending(kv => kv.Value).Take(200).Select(kv => kv.Key + "\t" + kv.Value).ToArray()); } catch { }
    }
}

// ---------------- Notas del calendario (notas.txt) ----------------
static class Notes
{
    static string FilePath { get { return Path.Combine(Config.Dir, "notas.txt"); } }
    static Dictionary<string, string> notes;

    static void Load()
    {
        if (notes != null) return;
        notes = new Dictionary<string, string>();
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var l in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                int t = l.IndexOf('\t'); if (t <= 0) continue;
                notes[l.Substring(0, t)] = l.Substring(t + 1).Replace("\\n", "\n").Replace("\\\\", "\\");
            }
        }
        catch { }
    }

    static string Key(DateTime d) { return d.ToString("yyyy-MM-dd"); }
    public static string Get(DateTime d) { Load(); string s; return notes.TryGetValue(Key(d), out s) ? s : ""; }
    public static bool Has(DateTime d) { return Get(d).Trim().Length > 0; }

    public static void Set(DateTime d, string text)
    {
        Load();
        if (string.IsNullOrWhiteSpace(text)) notes.Remove(Key(d)); else notes[Key(d)] = text.Replace("\r", "");
        try { File.WriteAllLines(FilePath, notes.OrderBy(kv => kv.Key).Select(kv => kv.Key + "\t" + kv.Value.Replace("\\", "\\\\").Replace("\n", "\\n")).ToArray(), Encoding.UTF8); } catch { }
    }
}

// ---------------- Historial del portapapeles (solo en memoria) ----------------
class ClipWatcher : NativeWindow
{
    public static readonly List<string> Items = new List<string>();
    public static ClipWatcher Instance;

    public static void Start()
    {
        Instance = new ClipWatcher();
        Instance.CreateHandle(new CreateParams { Parent = new IntPtr(-3) });     // HWND_MESSAGE
        Native.AddClipboardFormatListener(Instance.Handle);
    }

    public static void Stop() { try { if (Instance != null) { Native.RemoveClipboardFormatListener(Instance.Handle); Instance.DestroyHandle(); } } catch { } }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x031D)
            try
            {
                if (Clipboard.ContainsText())
                {
                    string t = Clipboard.GetText();
                    if (t.Length > 0 && t.Length <= 4000)
                    {
                        Items.Remove(t); Items.Insert(0, t);
                        if (Items.Count > 30) Items.RemoveAt(Items.Count - 1);
                    }
                }
            }
            catch { }
        base.WndProc(ref m);
    }
}

// ---------------- Comandos propios del lanzador (comandos.txt) ----------------
static class Commands
{
    public static string FilePath { get { return Path.Combine(Config.Dir, "comandos.txt"); } }

    public static void EnsureFile()
    {
        try
        {
            if (File.Exists(FilePath)) return;
            File.WriteAllLines(FilePath, new[]
            {
                "# Comandos propios del lanzador. Formato:  nombre = comando",
                "# El comando se ejecuta como si lo escribieras en Ejecutar (Win+R).",
                "Carpeta de descargas = %USERPROFILE%\\Downloads",
                "Administrador de tareas = taskmgr",
                "Recortes (captura) = ms-screenclip:",
                "# Apagar en 30 minutos = shutdown /s /t 1800",
                "# Cancelar apagado = shutdown /a"
            }, Encoding.UTF8);
        }
        catch { }
    }

    public static List<KeyValuePair<string, string>> Load()
    {
        var l = new List<KeyValuePair<string, string>>();
        try
        {
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                string s = raw.Trim(); if (s.Length == 0 || s.StartsWith("#")) continue;
                int i = s.IndexOf('='); if (i <= 0) continue;
                l.Add(new KeyValuePair<string, string>(s.Substring(0, i).Trim(), Environment.ExpandEnvironmentVariables(s.Substring(i + 1).Trim())));
            }
        }
        catch { }
        return l;
    }

    public static void Run(string cmd, bool admin)
    {
        try
        {
            string file = cmd, args = "";
            if (!File.Exists(cmd) && !Directory.Exists(cmd) && !cmd.Contains("://") && !cmd.EndsWith(":"))
            {
                int sp = cmd.StartsWith("\"") ? cmd.IndexOf('"', 1) + 1 : cmd.IndexOf(' ');
                if (sp > 0) { file = cmd.Substring(0, sp).Trim('"'); args = cmd.Substring(sp).Trim(); }
            }
            var psi = new ProcessStartInfo(file, args) { UseShellExecute = true };
            if (admin) psi.Verb = "runas";
            Process.Start(psi);
        }
        catch (Exception e) { Log.Error("ejecutar " + cmd, e); }
    }
}

// ---------------- Exportar / importar configuración ----------------
static class ConfigIO
{
    static readonly string[] Files = { "ajustes.ini", "atajos.ini", "reglas.txt", "comandos.txt" };

    public static bool Export(string zip)
    {
        try
        {
            if (File.Exists(zip)) File.Delete(zip);
            using (var a = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var f in Files) { string p = Path.Combine(Config.Dir, f); if (File.Exists(p)) a.CreateEntryFromFile(p, f); }
            return true;
        }
        catch (Exception e) { Log.Error("exportar", e); return false; }
    }

    public static bool Import(string zip)
    {
        try
        {
            using (var a = ZipFile.OpenRead(zip))
                foreach (var e in a.Entries)
                    if (Files.Contains(e.FullName)) e.ExtractToFile(Path.Combine(Config.Dir, e.FullName), true);
            return true;
        }
        catch (Exception e) { Log.Error("importar", e); return false; }
    }
}
