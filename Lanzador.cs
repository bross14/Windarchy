// Lanzador: apps, acciones, ajustes de Windows, comandos, calculadora, unidades y modos
// "/" archivos · "," ventanas · ":" emoji · "@" portapapeles · "?" web.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class AppEntry
{
    public string Name, Target, Hint, IconPath, Kind = "app";
    public Action Act;
    public bool Builtin;
    public IntPtr Window;
    public int Score;
}

// Apps portables del perfil (apps\apps.txt, lo escribe perfil-windarchy\apps\instalar-apps.ps1).
// Formato:  Nombre | ruta del exe (relativa a apps\) | terminal (1 = se abre dentro de la terminal) | argumentos
class PortableApp { public string Name, Exe, Args = ""; public bool Terminal; }

// Apps empaquetadas (Tienda o MSIX: WhatsApp, Terminal, Calculadora…). No dejan .lnk en el menú Inicio: se leen de
// shell:AppsFolder y se abren por su AUMID. En caché; se refrescan en segundo plano como mucho una vez por minuto.
static class AppsTienda
{
    static List<KeyValuePair<string, string>> cache;
    static DateTime leido; static bool leyendo;
    static readonly object cerrojo = new object();

    // Un AUMID es "Familia_id!App"; las apps de escritorio tienen una ruta (con \) o un GUID de carpeta.
    public static bool EsAumid(string p) { return !string.IsNullOrEmpty(p) && p.IndexOf('!') > 0 && p.IndexOf('!') < p.Length - 1 && p.IndexOfAny(new[] { '\\', '/', ':' }) < 0; }

    static object Llamar(object o, string m, params object[] a) { return o.GetType().InvokeMember(m, System.Reflection.BindingFlags.InvokeMethod, null, o, a); }
    static object Prop(object o, string p) { return o.GetType().InvokeMember(p, System.Reflection.BindingFlags.GetProperty, null, o, null); }

    static List<KeyValuePair<string, string>> Leer()
    {
        var l = new List<KeyValuePair<string, string>>();
        object sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        try
        {
            object dir = Llamar(sh, "NameSpace", "shell:AppsFolder"); if (dir == null) return l;
            object items = Llamar(dir, "Items");
            int n = Convert.ToInt32(Prop(items, "Count"));
            for (int i = 0; i < n; i++)
            {
                object it = Llamar(items, "Item", i); if (it == null) continue;
                string name = Prop(it, "Name") as string, path = Prop(it, "Path") as string;
                if (!string.IsNullOrEmpty(name) && EsAumid(path)) l.Add(new KeyValuePair<string, string>(name, path));
            }
        }
        finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sh); }
        return l;
    }

    public static List<KeyValuePair<string, string>> Load()
    {
        lock (cerrojo)
            if (cache != null)
            {
                if (!leyendo && (DateTime.Now - leido).TotalSeconds > 60) Refrescar();
                return cache;
            }
        List<KeyValuePair<string, string>> l;
        try { l = Leer(); } catch (Exception e) { Log.Error("apps de la Tienda", e); l = new List<KeyValuePair<string, string>>(); }
        lock (cerrojo) { cache = l; leido = DateTime.Now; }
        return l;
    }

    static void Refrescar()
    {
        leyendo = true;
        var t = new Thread(delegate ()
        {
            try { var l = Leer(); lock (cerrojo) { cache = l; leido = DateTime.Now; } }
            catch (Exception e) { Log.Error("apps de la Tienda", e); }
            finally { leyendo = false; }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    public static void Run(string aumid) { Process.Start("explorer.exe", "shell:AppsFolder\\" + aumid); }
}

static class PortableApps
{
    public static string Dir { get { return Path.Combine(Config.Dir, "apps"); } }

    public static List<PortableApp> Parse(IEnumerable<string> lines, string dir)
    {
        var l = new List<PortableApp>();
        foreach (var raw in lines)
        {
            string s = raw.Trim(); if (s.Length == 0 || s.StartsWith("#")) continue;
            var p = s.Split('|').Select(x => x.Trim()).ToArray();
            if (p.Length < 2 || p[0].Length == 0 || p[1].Length == 0) continue;
            l.Add(new PortableApp
            {
                Name = p[0],
                Exe = Path.IsPathRooted(p[1]) ? p[1] : Path.Combine(dir, p[1]),
                Terminal = p.Length > 2 && p[2] == "1",
                Args = p.Length > 3 ? p[3] : ""
            });
        }
        return l;
    }

    public static List<PortableApp> Load()
    {
        try
        {
            string f = Path.Combine(Dir, "apps.txt");
            if (!File.Exists(f)) return new List<PortableApp>();
            return Parse(File.ReadAllLines(f), Dir).Where(a => File.Exists(a.Exe)).ToList();
        }
        catch (Exception e) { Log.Error("apps portables", e); return new List<PortableApp>(); }
    }

    static string Q(string s) { return "\"" + s + "\""; }

    // Línea de órdenes para abrir una app de terminal con la terminal configurada.
    public static void ForTerminal(PortableApp a, string terminal, out string file, out string args)
    {
        string t = Path.GetFileName(terminal).ToLowerInvariant();
        string inner = Q(a.Exe) + (a.Args.Length > 0 ? " " + a.Args : "");
        if (t == "alacritty.exe" || t == "wezterm.exe") { file = terminal; args = (t == "wezterm.exe" ? "start -- " : "-e ") + inner; }
        else if (t == "wt.exe") { file = terminal; args = inner; }
        else { file = a.Exe; args = a.Args; }   // sin terminal conocida: la app abre su propia consola
    }

    public static void Run(PortableApp a)
    {
        try
        {
            string file = a.Exe, args = a.Args;
            if (a.Terminal) ForTerminal(a, Launcher.TerminalPath(), out file, out args);
            Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
        }
        catch (Exception e) { Log.Error("abrir " + a.Name, e); }
    }
}

class Launcher : Form
{
    readonly TextBox box; readonly ListBox list; readonly float S;
    readonly Anim fadeIn = new Anim();
    readonly Font fName, fHint, fGlyph, fEmoji = Fonts.Make(12f);
    List<AppEntry> apps = new List<AppEntry>(), shown = new List<AppEntry>();
    static List<string> files; static volatile bool filesLoading;
    readonly System.Windows.Forms.Timer pasteTimer = new System.Windows.Forms.Timer { Interval = 140 };
    string pasteText;

    public static string TerminalPath()
    {
        string own = Config.ExpandirRuta(Config.Terminal);
        if (own.Length > 0 && File.Exists(own)) return own;
        string wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe");
        return File.Exists(wt) ? wt : "powershell.exe";
    }

    public Launcher()
    {
        S = Shell.S;
        fName = Fonts.Make(10f); fHint = Fonts.Make(8f); fGlyph = Fonts.Make(9f, FontStyle.Bold);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Surface; KeyPreview = true; Text = L.T("Lanzador", "Launcher");
        int W = P(640);
        box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, Font = Fonts.Make(11f) };
        box.SetBounds(P(48), P(19), W - P(66), P(26));
        list = new ListBox { BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = P(38), Font = fName, IntegralHeight = false };
        list.SetBounds(P(8), P(62), W - P(16), list.ItemHeight * 9);
        ClientSize = new Size(W, list.Bottom + P(30));
        Controls.Add(box); Controls.Add(list);
        box.TextChanged += delegate { Filter(); };
        list.DrawItem += DrawEntry;
        list.MouseClick += delegate { Launch(false); };
        Deactivate += delegate { Hide(); };
        pasteTimer.Tick += delegate
        {
            pasteTimer.Stop();
            try { Clipboard.SetText(pasteText); } catch { }
            Native.keybd_event(0x11, 0, 0, UIntPtr.Zero); Native.keybd_event(0x56, 0, 0, UIntPtr.Zero);
            Native.keybd_event(0x56, 0, 2, UIntPtr.Zero); Native.keybd_event(0x11, 0, 2, UIntPtr.Zero);
        };
    }

    int P(float v) { return (int)Math.Round(v * S); }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, 2); Native.Border(Handle, Native.ColorRef(Theme.Accent)); }

    public void Recolor()
    {
        BackColor = box.BackColor = list.BackColor = Theme.Surface; box.ForeColor = list.ForeColor = Theme.Text;
        if (IsHandleCreated) Native.Border(Handle, Native.ColorRef(Theme.Accent));
        Invalidate(); list.Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var p = new Pen(Theme.Line, 1)) g.DrawLine(p, 0, P(54), ClientSize.Width, P(54));
        float cx = P(26) - 1.5f * S, cy = P(27) - 1.5f * S, rad = 5.5f * S;
        using (var p = new Pen(Theme.Accent, 2.2f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        { g.DrawEllipse(p, cx - rad, cy - rad, rad * 2, rad * 2); g.DrawLine(p, cx + rad * 0.72f, cy + rad * 0.72f, cx + rad * 1.45f, cy + rad * 1.45f); }
        string hint = L.T("/ archivos   , ventanas   : emoji   @ portapapeles   ? web   ·   Ctrl+Mayús+Intro: como administrador",
                          "/ files   , windows   : emoji   @ clipboard   ? web   ·   Ctrl+Shift+Enter: run as admin");
        UI.Str(g, hint, fHint, new RectangleF(P(14), ClientSize.Height - P(28), ClientSize.Width - P(28), P(24)), UI.Faint, StringAlignment.Near);
    }

    // ---------- entradas ----------
    void LoadApps()
    {
        apps = new List<AppEntry>();
        Action<string, string, string, Action> act = (n, h, kind, a) => apps.Add(new AppEntry { Name = n, Hint = h, Act = a, Builtin = true, Kind = kind });
        act(L.T("Terminal", "Terminal"), KeyFor("terminal", "terminal"), "sys", delegate { Shell.RunAction("terminal"); });
        act(L.T("Terminal (administrador)", "Terminal (administrator)"), "admin", "sys", delegate { Shell.RunAction("terminal_admin"); });
        act(L.T("Archivos", "Files"), L.T("explorador", "explorer"), "sys", delegate { Commands.Run("explorer.exe", false); });
        act(L.T("Configuración de Windows", "Windows Settings"), "sistema", "sys", delegate { UI.Open("ms-settings:"); });
        act(L.T("Ajustes de Mosaico", "Mosaico settings"), KeyFor("ajustes", "mosaico"), "mos", delegate { Shell.RunAction("ajustes"); });
        act(L.T("Panel rápido", "Quick panel"), KeyFor("panel_rapido", "mosaico"), "mos", delegate { Shell.RunAction("panel_rapido"); });
        act(L.T("Vista general de escritorios", "Desktop overview"), KeyFor("vista_general", "mosaico"), "mos", delegate { Shell.RunAction("vista_general"); });
        act(L.T("Atajos de teclado", "Keyboard shortcuts"), KeyFor("atajos", "mosaico"), "mos", delegate { Shell.RunAction("atajos"); });
        act(L.T("Cambiar de tema", "Next theme"), "mosaico", "mos", delegate { Shell.RunAction("tema_siguiente"); });
        act(L.T("Captura de pantalla", "Screenshot"), KeyFor("captura", "sistema"), "sys", delegate { Shell.RunAction("captura"); });
        act(L.T("Bloquear", "Lock"), L.T("energía", "power"), "pwr", delegate { Shell.Power("lock"); });
        act(L.T("Suspender", "Sleep"), L.T("energía", "power"), "pwr", delegate { Shell.Power("sleep"); });
        act(L.T("Cerrar sesión", "Sign out"), L.T("energía", "power"), "pwr", delegate { Shell.Power("logoff"); });
        act(L.T("Reiniciar", "Restart"), L.T("energía", "power"), "pwr", delegate { Shell.Power("reboot"); });
        act(L.T("Apagar", "Shut down"), L.T("energía", "power"), "pwr", delegate { Shell.Power("off"); });
        act(Sesion.Activa ? L.T("Volver a Windows (salir del modo sesión)", "Back to Windows (leave session)") : L.T("Entrar en el modo sesión", "Enter session mode"),
            KeyFor("sesion", "mosaico"), "mos", delegate { Shell.RunAction("sesion"); });
        act(L.T("Salir de Mosaico", "Quit Mosaico"), "mosaico", "mos", delegate { Shell.Quit(); });
        foreach (var c in Commands.Load())
            apps.Add(new AppEntry { Name = c.Key, Target = c.Value, Hint = L.T("comando", "command"), Kind = "cmd" });
        foreach (var s in SettingsPages())
            apps.Add(new AppEntry { Name = s[0], Target = s[1], Hint = L.T("ajustes", "settings"), Kind = "set" });
        var seen = new HashSet<string>(apps.Select(a => a.Name.ToLowerInvariant()));
        foreach (var p in PortableApps.Load())
        {
            var app = p;
            if (!seen.Add(app.Name.ToLowerInvariant())) continue;
            apps.Add(new AppEntry { Name = app.Name, Hint = app.Terminal ? L.T("terminal", "terminal") : "app", IconPath = app.Exe, Target = app.Exe, Act = delegate { PortableApps.Run(app); } });
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Environment.GetFolderPath(Environment.SpecialFolder.Programs) })
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".lnk" && ext != ".url" && ext != ".appref-ms") continue;
                    string name = Path.GetFileNameWithoutExtension(f), low = name.ToLowerInvariant();
                    if (low.Contains("uninstall") || low.Contains("desinstal") || !seen.Add(low)) continue;
                    apps.Add(new AppEntry { Name = name, Target = f, IconPath = f, Hint = "app" });
                }
            }
            catch { }
        }
        foreach (var s in AppsTienda.Load())     // después de los .lnk: si una app tiene los dos, gana el acceso directo
        {
            string aumid = s.Value;
            if (!seen.Add(s.Key.ToLowerInvariant())) continue;
            apps.Add(new AppEntry { Name = s.Key, IconPath = "shell:AppsFolder\\" + aumid, Hint = "app", Act = delegate { AppsTienda.Run(aumid); } });
        }
    }

    static string KeyFor(string action, string fallback)
    {
        var b = KeyBinds.For(action);
        if (action == "lanzador" && KeyBinds.SuperAlone == "lanzador") return "Super";
        return b.Count > 0 ? KeyBinds.Describe(b[0]) : fallback;
    }

    static string[][] SettingsPages()
    {
        string[][] p =
        {
            new[] { "Wi-Fi", "Wi-Fi", "ms-settings:network-wifi" }, new[] { "Bluetooth", "Bluetooth", "ms-settings:bluetooth" },
            new[] { "Pantalla", "Display", "ms-settings:display" }, new[] { "Sonido", "Sound", "ms-settings:sound" },
            new[] { "Notificaciones", "Notifications", "ms-settings:notifications" }, new[] { "Energía y suspensión", "Power & sleep", "ms-settings:powersleep" },
            new[] { "Batería", "Battery", "ms-settings:batterysaver" }, new[] { "Almacenamiento", "Storage", "ms-settings:storagesense" },
            new[] { "Aplicaciones instaladas", "Installed apps", "ms-settings:appsfeatures" }, new[] { "Aplicaciones de inicio", "Startup apps", "ms-settings:startupapps" },
            new[] { "Fondo de pantalla", "Background", "ms-settings:personalization-background" }, new[] { "Colores", "Colors", "ms-settings:personalization-colors" },
            new[] { "Fecha y hora", "Date & time", "ms-settings:dateandtime" }, new[] { "Idioma y región", "Language & region", "ms-settings:regionlanguage" },
            new[] { "Escritura y teclado", "Typing", "ms-settings:typing" }, new[] { "Ratón y panel táctil", "Mouse & touchpad", "ms-settings:mousetouchpad" },
            new[] { "Windows Update", "Windows Update", "ms-settings:windowsupdate" }, new[] { "Privacidad", "Privacy", "ms-settings:privacy" },
            new[] { "Ubicación", "Location", "ms-settings:privacy-location" }, new[] { "Cuentas", "Accounts", "ms-settings:yourinfo" },
            new[] { "Impresoras", "Printers", "ms-settings:printers" }, new[] { "VPN", "VPN", "ms-settings:network-vpn" },
            new[] { "Proxy", "Proxy", "ms-settings:network-proxy" }, new[] { "Accesibilidad", "Accessibility", "ms-settings:easeofaccess" },
            new[] { "Proyectar en pantalla", "Project", "ms-settings:project" }, new[] { "Multitarea", "Multitasking", "ms-settings:multitasking" }
        };
        return p.Select(x => new[] { L.T("Ajustes: ", "Settings: ") + (L.En ? x[1] : x[0]), x[2] }).ToArray();
    }

    static readonly string[] Emoji =
    {
        "😀 sonrisa smile feliz happy", "😂 risa llorar laugh", "🤣 carcajada rofl", "😊 contento blush", "😍 enamorado love eyes", "😘 beso kiss",
        "😎 gafas cool", "🤔 pensar think", "😅 sudor sweat", "😢 triste sad cry", "😭 llorar sob", "😡 enfadado angry", "😴 dormir sleep",
        "🤯 explota mind blown", "🥳 fiesta party", "😇 angel", "🙃 al reves upside", "😉 guiño wink", "😬 mueca grimace", "🤗 abrazo hug",
        "🙏 gracias por favor pray thanks", "👍 bien ok like thumbs up", "👎 mal dislike thumbs down", "👏 aplausos clap", "🙌 celebrar raise hands",
        "👋 hola adios wave hello", "✌️ paz peace victory", "🤝 trato handshake", "💪 fuerza strong", "👀 ojos eyes look", "🫡 saludo salute",
        "❤️ corazon heart love", "🧡 naranja orange heart", "💚 verde green heart", "💙 azul blue heart", "💜 morado purple heart", "🖤 negro black heart",
        "💔 roto broken heart", "✨ brillo sparkles", "🔥 fuego fire", "⭐ estrella star", "🌟 brillante star", "⚡ rayo energia zap", "💯 cien hundred",
        "✅ hecho check ok done", "❌ no cruz cross", "⚠️ aviso warning", "❓ pregunta question", "❗ exclamacion", "💡 idea bulb", "📌 chincheta pin",
        "📎 clip", "📝 nota memo", "📅 calendario calendar", "⏰ alarma alarm clock", "⌛ reloj arena hourglass", "📷 camara camera", "🎵 musica music",
        "🎉 fiesta tada", "🎁 regalo gift", "🎂 pastel cumpleaños cake birthday", "☕ cafe coffee", "🍕 pizza", "🍔 hamburguesa burger", "🍺 cerveza beer",
        "🍷 vino wine", "🍎 manzana apple", "🌮 taco", "🍣 sushi", "🚀 cohete rocket", "🚗 coche car", "✈️ avion plane", "🏠 casa home", "🌍 mundo world",
        "☀️ sol sun", "🌙 luna moon", "🌧️ lluvia rain", "❄️ nieve snow", "🌈 arcoiris rainbow", "🌱 planta plant", "🌸 flor flower", "🐶 perro dog",
        "🐱 gato cat", "🐼 panda", "🦊 zorro fox", "🐧 pinguino penguin linux", "🦄 unicornio unicorn", "💻 portatil laptop", "🖥️ ordenador computer",
        "⌨️ teclado keyboard", "🖱️ raton mouse", "📱 movil phone", "🔋 bateria battery", "🔌 enchufe plug", "💾 disco save", "🔒 candado lock",
        "🔑 llave key", "⚙️ engranaje settings gear", "🛠️ herramientas tools", "🐛 bicho bug", "📦 paquete package", "📈 subir chart up", "📉 bajar chart down",
        "💰 dinero money", "💸 gastar money", "🧠 cerebro brain", "👻 fantasma ghost", "💀 calavera skull", "🤖 robot", "👽 alien", "🎮 juego game",
        "⚽ futbol soccer", "🏀 baloncesto basketball", "🏆 trofeo trophy", "🥇 oro gold medal", "🎯 diana target", "♻️ reciclar recycle", "🇪🇸 españa spain",
        "🇦🇷 argentina", "🇲🇽 mexico", "🇨🇱 chile", "🇨🇴 colombia", "🇺🇸 eeuu usa", "→ flecha derecha arrow right", "← flecha izquierda arrow left",
        "✓ check", "• punto bullet", "— raya dash", "… puntos ellipsis", "© copyright", "€ euro", "° grado degree"
    };

    static void StartFileScan()
    {
        if (files != null || filesLoading) return;
        filesLoading = true;
        var t = new Thread(delegate ()
        {
            var l = new List<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roots = new[] { "Desktop", "Documents", "Downloads", "Pictures", "Videos", "Music", "OneDrive" }.Select(d => Path.Combine(home, d)).Where(Directory.Exists).ToList();
            var stack = new Stack<KeyValuePair<string, int>>(roots.Select(r => new KeyValuePair<string, int>(r, 0)));
            while (stack.Count > 0 && l.Count < 15000)
            {
                var cur = stack.Pop();
                try
                {
                    foreach (var f in Directory.GetFiles(cur.Key)) l.Add(f);
                    if (cur.Value < 5) foreach (var d in Directory.GetDirectories(cur.Key))
                    {
                        string n = Path.GetFileName(d);
                        if (n.StartsWith(".") || n == "node_modules" || n == "AppData") continue;
                        stack.Push(new KeyValuePair<string, int>(d, cur.Value + 1));
                    }
                }
                catch { }
            }
            files = l; filesLoading = false;
        });
        t.IsBackground = true; t.Start();
    }

    // ---------- búsqueda ----------
    public static int Score(string name, string q)
    {
        if (q.Length == 0) return 1;
        name = name.ToLowerInvariant();
        int idx = name.IndexOf(q, StringComparison.Ordinal);
        if (idx == 0) return 1000 - name.Length;
        if (idx > 0) return (name[idx - 1] == ' ' || name[idx - 1] == '-' || name[idx - 1] == '_' ? 800 : 600) - name.Length;
        int pos = 0, last = -1, gaps = 0;
        foreach (char c in q)
        {
            if (c == ' ') continue;
            int f = name.IndexOf(c, pos);
            if (f < 0) return -1;
            if (last >= 0) gaps += f - last - 1;
            last = f; pos = f + 1;
        }
        return Math.Max(1, 300 - gaps * 6 - name.Length);
    }

    void Filter()
    {
        string raw = box.Text, q = raw.Trim().ToLowerInvariant();
        var res = new List<AppEntry>();
        if (raw.StartsWith(","))
        {
            string k = q.Substring(1).Trim();
            foreach (var h in Shell.Ws.All().Where(Native.IsWindow))
            {
                string t = Native.Title(h); int s = Score(t, k); if (s < 0) continue;
                int w = Shell.Ws.WorkspaceOf(h);
                var win = h;
                res.Add(new AppEntry { Name = t, Window = h, Score = s, Kind = "win", Hint = w == 0 ? L.T("cajón", "scratchpad") : L.T("escritorio ", "desktop ") + Config.WsName(w), Act = delegate { if (Shell.Ws.WorkspaceOf(win) == 0) Shell.RunAction("cajon"); else Shell.Focus(win); } });
            }
            res = res.OrderByDescending(a => a.Score).ToList();
        }
        else if (raw.StartsWith(":"))
        {
            string k = q.Substring(1).Trim();
            foreach (var e in Emoji)
            {
                int sp = e.IndexOf(' '); string em = e.Substring(0, sp), words = e.Substring(sp + 1);
                int s = k.Length == 0 ? 1 : words.Split(' ').Max(w => Score(w, k)); if (s < 0) continue;
                res.Add(new AppEntry { Name = em + "   " + words.Split(' ')[0], Hint = L.T("Intro: pegar", "Enter: paste"), Score = s, Kind = "emoji", Act = delegate { PasteSoon(em); } });
            }
            res = res.OrderByDescending(a => a.Score).ToList();
        }
        else if (raw.StartsWith("@"))
        {
            string k = q.Substring(1).Trim();
            foreach (var t in ClipWatcher.Items)
            {
                string one = t.Replace("\r", " ").Replace("\n", " ⏎ ");
                if (k.Length > 0 && Score(one, k) < 0) continue;
                var txt = t;
                res.Add(new AppEntry { Name = one.Length > 90 ? one.Substring(0, 89) + "…" : one, Hint = L.T("Intro: pegar", "Enter: paste"), Kind = "clip", Act = delegate { PasteSoon(txt); } });
            }
            if (res.Count == 0) res.Add(new AppEntry { Name = L.T("El historial está vacío: copia algo con Ctrl+C", "History is empty: copy something with Ctrl+C"), Hint = "", Kind = "info" });
        }
        else if (raw.StartsWith("/"))
        {
            string k = q.Substring(1).Trim();
            StartFileScan();
            if (files == null) res.Add(new AppEntry { Name = L.T("Indexando archivos…", "Indexing files…"), Kind = "info" });
            else if (k.Length > 0)
                res = files.Select(f => new { f, s = Score(Path.GetFileName(f), k) }).Where(x => x.s >= 0).OrderByDescending(x => x.s).Take(60)
                           .Select(x => new AppEntry { Name = Path.GetFileName(x.f), Target = x.f, IconPath = x.f, Hint = ShortDir(x.f), Kind = "file" }).ToList();
            else res.Add(new AppEntry { Name = L.T("Escribe el nombre de un archivo", "Type a file name"), Kind = "info" });
        }
        else if (raw.StartsWith("?"))
        {
            string k = raw.Substring(1).Trim();
            if (k.Length > 0) res.Add(WebEntry(k));
        }
        else
        {
            if (q.Length == 0)
            {
                var top = apps.Where(a => Usage.Count(a.Name) > 0).OrderByDescending(a => Usage.Count(a.Name)).Take(6).ToList();
                res = top.Concat(apps.Where(a => !top.Contains(a) && a.Builtin && a.Kind != "pwr")).Concat(apps.Where(a => !top.Contains(a) && !a.Builtin && a.Kind == "app").OrderBy(a => a.Name)).ToList();
            }
            else
            {
                foreach (var a in apps) { int s = Score(a.Name, q); if (s >= 0) { a.Score = s + Math.Min(50, Usage.Count(a.Name)) * 4 + (a.Kind == "set" ? -40 : 0); res.Add(a); } }
                res = res.OrderByDescending(a => a.Score).ThenBy(a => a.Name).ToList();
                double v; string conv;
                if (Units.TryConvert(raw, out conv)) { string r = conv.Substring(conv.IndexOf('=') + 1).Trim(); res.Insert(0, new AppEntry { Name = conv, Hint = L.T("Intro: copiar", "Enter: copy"), Kind = "calc", Act = delegate { Copy(r); } }); }
                else if (Calc.LooksLikeMath(raw) && Calc.TryEval(raw, out v)) { string r = Calc.Format(v); res.Insert(0, new AppEntry { Name = "= " + r, Hint = L.T("Intro: copiar", "Enter: copy"), Kind = "calc", Act = delegate { Copy(r); } }); }
                res.Add(WebEntry(raw.Trim()));
            }
        }
        shown = res;
        list.BeginUpdate(); list.Items.Clear();
        foreach (var a in shown) list.Items.Add(a.Name);
        list.EndUpdate();
        if (shown.Count > 0) list.SelectedIndex = 0;
        list.Invalidate();
    }

    static string ShortDir(string f)
    {
        string d = Path.GetDirectoryName(f), home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return d.StartsWith(home, StringComparison.OrdinalIgnoreCase) ? "~" + d.Substring(home.Length) : d;
    }

    static AppEntry WebEntry(string q)
    {
        return new AppEntry { Name = L.T("Buscar en la web: ", "Search the web: ") + q, Hint = "DuckDuckGo", Kind = "web", Act = delegate { UI.Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(q)); } };
    }

    void Copy(string t) { try { Clipboard.SetText(t); Shell.Osd(L.T("Copiado: ", "Copied: ") + t, -1); } catch { } }

    void PasteSoon(string t) { pasteText = t; pasteTimer.Stop(); pasteTimer.Start(); }

    // ---------- dibujo de la lista ----------
    void DrawEntry(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= shown.Count) return;
        var a = shown[e.Index]; bool sel = (e.State & DrawItemState.Selected) != 0;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color back = sel ? Theme.Sel : Theme.Surface;
        using (var b = new SolidBrush(back)) g.FillRectangle(b, e.Bounds);
        if (sel) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, e.Bounds.X, e.Bounds.Y + P(9), P(3), e.Bounds.Height - P(18));
        var ir = new RectangleF(e.Bounds.X + P(14), e.Bounds.Y + (e.Bounds.Height - P(20)) / 2f, P(20), P(20));
        if (a.Window != IntPtr.Zero) AppIcons.Draw(g, a.Window, ir, false, fHint);
        else if (a.IconPath != null) AppIcons.DrawFile(g, a.IconPath, ir, fGlyph);
        else if (a.Kind != "emoji" && a.Kind != "info") AppIcons.DrawGlyph(g, a.Kind == "calc" ? "=" : a.Kind == "web" ? "?" : a.Kind == "set" ? "⚙" : a.Kind == "cmd" ? ">" : a.Kind == "pwr" ? "⏻" : a.Name.Substring(0, 1), ir, fGlyph);
        float tx = a.Kind == "emoji" || a.Kind == "info" ? P(16) : P(44);
        UI.Str(g, a.Name, a.Kind == "emoji" ? fEmoji : fName, new RectangleF(e.Bounds.X + tx, e.Bounds.Y, e.Bounds.Width - tx - P(190), e.Bounds.Height), sel ? Theme.Accent : Theme.Text, StringAlignment.Near);
        UI.Str(g, a.Hint ?? "", fHint, new RectangleF(e.Bounds.Right - P(196), e.Bounds.Y, P(184), e.Bounds.Height), Theme.Muted, StringAlignment.Far);
    }

    void Launch(bool admin)
    {
        int i = list.SelectedIndex; if (i < 0 || i >= shown.Count) return;
        var a = shown[i];
        if (a.Kind == "info") return;
        Hide();
        if (a.Kind == "app" || a.Kind == "sys" || a.Kind == "mos" || a.Kind == "cmd" || a.Kind == "set") Usage.Hit(a.Name);
        try
        {
            if (admin && a.Name.StartsWith(L.T("Terminal", "Terminal"))) Shell.RunAction("terminal_admin");
            else if (a.Act != null) a.Act();
            else if (a.Target != null) Commands.Run(a.Target, admin);
        }
        catch (Exception ex) { Log.Error("lanzar " + a.Name, ex); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Hide(); return true; }
        if (keyData == (Keys.Enter | Keys.Control | Keys.Shift)) { Launch(true); return true; }
        if (keyData == Keys.Enter) { Launch(false); return true; }
        if ((keyData == Keys.Down || keyData == (Keys.Tab)) && list.Items.Count > 0) { list.SelectedIndex = (list.SelectedIndex + 1) % list.Items.Count; return true; }
        if ((keyData == Keys.Up || keyData == (Keys.Tab | Keys.Shift)) && list.Items.Count > 0) { list.SelectedIndex = (list.SelectedIndex - 1 + list.Items.Count) % list.Items.Count; return true; }
        if (keyData == Keys.PageDown && list.Items.Count > 0) { list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 8); return true; }
        if (keyData == Keys.PageUp && list.Items.Count > 0) { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 8); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void Toggle() { if (Visible) Hide(); else OpenWith(""); }

    public void OpenWith(string prefix)
    {
        LoadApps();
        box.Text = prefix; box.SelectionStart = box.Text.Length;
        Filter();
        var sc = Screen.PrimaryScreen.Bounds;
        Location = new Point(sc.X + (sc.Width - Width) / 2, sc.Y + (int)(sc.Height * 0.18));
        Opacity = 0;
        Show(); Activate(); Native.ForceForeground(Handle); box.Focus();
        fadeIn.Start(110, p => Opacity = p, null);
    }
}
