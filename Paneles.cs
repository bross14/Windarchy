// Paneles: Bluetooth, panel rápido, ajustes con pestañas, indicadores en pantalla, atajos, vista general y miniaturas.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.Devices.Radios;

// ---------------- Bluetooth ----------------
class BluetoothFlyout : Flyout
{
    readonly List<KeyValuePair<Rectangle, Action>> clicks = new List<KeyValuePair<Rectangle, Action>>();
    bool loading;

    public BluetoothFlyout() : base(320) { Height = P(220); }

    protected override void BeforeShow()
    {
        loading = true;
        Radios.Poll(delegate { BtDevices.Poll(delegate { loading = false; try { BeginInvoke(new Action(Invalidate)); } catch { } }); });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e); clicks.Clear();
        int pad = P(16), w = ClientSize.Width, y = P(10);
        var mouse = PointToClient(Cursor.Position);
        var row = new Rectangle(P(8), y, w - P(16), P(38));
        bool on = Radios.Bluetooth == 1;
        Widgets.Toggle(g, row, "Bluetooth" + (Radios.Bluetooth < 0 ? L.T(" (no disponible)", " (unavailable)") : ""), on, FB, S, row.Contains(mouse));
        clicks.Add(new KeyValuePair<Rectangle, Action>(row, delegate { if (Radios.Bluetooth >= 0) Radios.Set(RadioKind.Bluetooth, !on, delegate { BtDevices.Poll(delegate { try { BeginInvoke(new Action(Invalidate)); } catch { } }); }); }));
        y += P(46); Sep(g, y, pad); y += P(8);
        UI.Str(g, L.T("Dispositivos emparejados", "Paired devices"), FS, new RectangleF(pad, y, w, P(20)), Theme.Muted, StringAlignment.Near); y += P(24);
        var list = BtDevices.List;
        if (loading && list.Count == 0) { UI.Str(g, L.T("Buscando…", "Loading…"), F, new RectangleF(pad, y, w, P(26)), Theme.Muted, StringAlignment.Near); y += P(30); }
        else if (list.Count == 0) { UI.Str(g, L.T("No hay dispositivos emparejados.", "No paired devices."), F, new RectangleF(pad, y, w, P(26)), Theme.Muted, StringAlignment.Near); y += P(30); }
        foreach (var d in list.Take(8))
        {
            var r = new Rectangle(P(8), y, w - P(16), P(34));
            if (r.Contains(mouse)) UI.Round(g, r, P(6), Theme.Sel);
            using (var b = new SolidBrush(d.Connected ? Theme.Accent : Theme.Line)) g.FillEllipse(b, r.X + P(10), r.Y + r.Height / 2f - P(4), P(8), P(8));
            UI.Str(g, d.Name, d.Connected ? FB : F, new RectangleF(r.X + P(26), r.Y, r.Width - P(120), r.Height), d.Connected ? Theme.Accent : Theme.Text, StringAlignment.Near);
            UI.Str(g, d.Connected ? L.T("conectado", "connected") : L.T("desconectado", "not connected"), FS, new RectangleF(r.Right - P(110), r.Y, P(100), r.Height), Theme.Muted, StringAlignment.Far);
            clicks.Add(new KeyValuePair<Rectangle, Action>(r, delegate { Hide(); UI.Open("ms-settings:bluetooth"); }));
            y += P(36);
        }
        y += P(4); Sep(g, y, pad);
        var setR = new Rectangle(w - pad - P(170), y + P(4), P(170), P(28));
        Link(g, setR, L.T("añadir o conectar dispositivo ›", "add or connect a device ›"), mouse, StringAlignment.Far);
        clicks.Add(new KeyValuePair<Rectangle, Action>(setR, delegate { Hide(); UI.Open("ms-settings:bluetooth"); }));
        int h = y + P(38);
        if (Height != h) { Height = h; Relocate(new Rectangle(Left, Top, Width, 1)); }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); foreach (var c in clicks) if (c.Key.Contains(e.Location)) { c.Value(); Invalidate(); return; } }
}

// ---------------- Panel rápido ----------------
class QuickPanel : Flyout
{
    readonly List<KeyValuePair<Rectangle, Action>> clicks = new List<KeyValuePair<Rectangle, Action>>();
    readonly List<SliderHit> sliders = new List<SliderHit>();
    SliderHit drag; int vol, bright = -1, power = -1; bool mute;

    public QuickPanel() : base(360) { Height = P(380); }

    protected override void BeforeShow()
    {
        Audio.Get(out vol, out mute); bright = Brightness.Get(); power = PowerMode.Get();
        Radios.Poll(delegate { try { BeginInvoke(new Action(Invalidate)); } catch { } });
    }

    void Tile(Graphics g, Rectangle r, string label, string sub, bool on, bool avail, Point mouse, Action act)
    {
        UI.Round(g, r, P(10), !avail ? Theme.Pill : on ? Theme.Accent : r.Contains(mouse) ? Theme.Sel : Theme.Pill);
        Color fc = on && avail ? Theme.OnAccent : avail ? Theme.Text : UI.Faint;
        UI.Str(g, label, FB, new RectangleF(r.X + P(12), r.Y + P(8), r.Width - P(16), P(22)), fc, StringAlignment.Near);
        UI.Str(g, sub, FS, new RectangleF(r.X + P(12), r.Y + P(30), r.Width - P(16), P(20)), on && avail ? Theme.OnAccent : Theme.Muted, StringAlignment.Near);
        if (avail) clicks.Add(new KeyValuePair<Rectangle, Action>(r, act));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e); clicks.Clear(); sliders.Clear();
        int pad = P(14), w = ClientSize.Width, y = P(14), gap = P(8);
        var mouse = PointToClient(Cursor.Position);
        int tw = (w - 2 * pad - gap) / 2, th = P(58);
        Func<int, int, Rectangle> cell = (c, r) => new Rectangle(pad + c * (tw + gap), y + r * (th + gap), tw, th);
        bool wifi = Radios.Wifi == 1, bt = Radios.Bluetooth == 1, air = Radios.Wifi == 0 && Radios.Bluetooth != 1;
        Tile(g, cell(0, 0), "Wi-Fi", wifi ? L.T("Encendido", "On") : L.T("Apagado", "Off"), wifi, Radios.Wifi >= 0, mouse, delegate { Radios.Set(RadioKind.WiFi, !wifi, RefreshLater); });
        Tile(g, cell(1, 0), "Bluetooth", bt ? L.T("Encendido", "On") : L.T("Apagado", "Off"), bt, Radios.Bluetooth >= 0, mouse, delegate { Radios.Set(RadioKind.Bluetooth, !bt, RefreshLater); });
        Tile(g, cell(0, 1), L.T("Modo avión", "Airplane"), L.T("Radios apagadas", "Radios off"), air, Radios.Wifi >= 0, mouse, delegate
        {
            bool turnOff = !air;
            Radios.Set(RadioKind.WiFi, !turnOff, RefreshLater); if (Radios.Bluetooth >= 0) Radios.Set(RadioKind.Bluetooth, false, RefreshLater);
        });
        Tile(g, cell(1, 1), L.T("Energía", "Power"), power >= 0 ? PowerMode.Name(power) : "—", power == 2, power >= 0, mouse, delegate { power = (power + 1) % 3; PowerMode.Set(power); power = PowerMode.Get(); });
        Tile(g, cell(0, 2), L.T("Mosaico auto", "Auto tiling"), Config.LayoutName(Config.LayoutFor(Shell.Ws.Current)), Config.AutoTile, true, mouse, delegate { Config.AutoTile = !Config.AutoTile; Config.Save(); Shell.ApplyConfig(false); });
        Tile(g, cell(1, 2), Theme.Light ? L.T("Tema claro", "Light theme") : L.T("Tema oscuro", "Dark theme"), Theme.Name, Theme.Light, true, mouse, delegate { Shell.ToggleLightDark(); Recolor(); });
        y += 3 * (th + gap) + P(4);
        Sep(g, y, pad); y += P(10);
        UI.Str(g, L.T("Volumen", "Volume") + "  " + (mute ? L.T("silenciado", "muted") : vol + "%"), FS, new RectangleF(pad, y, w, P(20)), Theme.Muted, StringAlignment.Near);
        var vt = new RectangleF(pad, y + P(28), w - 2 * pad, P(6)); Widgets.Slider(g, vt, vol, mute, S);
        sliders.Add(new SliderHit { Track = vt, Set = v => { vol = v; Audio.Set(v); if (mute && v > 0) { Audio.SetMute(false); mute = false; } Shell.ShowVolume(vol, mute); Invalidate(); } });
        y += P(48);
        if (bright >= 0)
        {
            UI.Str(g, L.T("Brillo", "Brightness") + "  " + bright + "%", FS, new RectangleF(pad, y, w, P(20)), Theme.Muted, StringAlignment.Near);
            var bt2 = new RectangleF(pad, y + P(28), w - 2 * pad, P(6)); Widgets.Slider(g, bt2, bright, false, S);
            sliders.Add(new SliderHit { Track = bt2, Set = v => { bright = v; Brightness.Set(v); Invalidate(); } });
            y += P(48);
        }
        Sep(g, y, pad); y += P(10);
        string[] names = { L.T("Captura", "Screenshot"), L.T("Ajustes", "Settings"), L.T("Bloquear", "Lock"), L.T("Atajos", "Shortcuts") };
        string[] acts = { "captura", "ajustes", "bloquear", "atajos" };
        int bw = (w - 2 * pad - 3 * P(6)) / 4;
        for (int i = 0; i < 4; i++)
        {
            var r = new Rectangle(pad + i * (bw + P(6)), y, bw, P(32));
            Widgets.Button(g, r, names[i], FS, r.Contains(mouse), false, S);
            var a = acts[i];
            clicks.Add(new KeyValuePair<Rectangle, Action>(r, delegate { Hide(); Shell.RunAction(a); }));
        }
        y += P(44);
        if (Height != y) { Height = y; Relocate(new Rectangle(Left, Top, Width, 1)); }
    }

    void RefreshLater() { try { BeginInvoke(new Action(Invalidate)); } catch { } }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        drag = sliders.FirstOrDefault(s => RectangleF.Inflate(s.Track, P(6), P(10)).Contains(e.Location));
        if (drag != null) { Capture = true; drag.Set((int)Math.Round(Widgets.Pct(drag.Track, e.X))); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag != null) drag.Set((int)Math.Round(Widgets.Pct(drag.Track, e.X))); else Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag != null) { drag = null; Capture = false; return; }
        foreach (var c in clicks) if (c.Key.Contains(e.Location)) { c.Value(); Invalidate(); return; }
    }
}

// ---------------- Ajustes con pestañas ----------------
class SettingsFlyout : Flyout
{
    int tab;
    readonly List<KeyValuePair<Rectangle, Action>> clicks = new List<KeyValuePair<Rectangle, Action>>();
    Point mouse;

    public SettingsFlyout() : base(470) { Height = P(560); }

    string[] Tabs { get { return L.En ? new[] { "Look", "Windows", "Bar", "Desktops", "General" } : new[] { "Aspecto", "Ventanas", "Barra", "Escritorios", "General" }; } }

    void AddClick(Rectangle r, Action a) { clicks.Add(new KeyValuePair<Rectangle, Action>(r, a)); }

    void Changed(bool wallpaper) { Config.Save(); Shell.ApplyConfig(wallpaper); Invalidate(); }

    int Label(Graphics g, int y, string t) { UI.Str(g, t, FS, new RectangleF(P(18), y, ClientSize.Width, P(20)), Theme.Muted, StringAlignment.Near); return y + P(24); }

    int Choice(Graphics g, int y, string[] opts, int sel, Action<int> set, int perRow)
    {
        int pad = P(18), w = ClientSize.Width, bw = (w - 2 * pad - (perRow - 1) * P(6)) / perRow;
        for (int i = 0; i < opts.Length; i++)
        {
            var r = new Rectangle(pad + (i % perRow) * (bw + P(6)), y + (i / perRow) * P(38), bw, P(32));
            Widgets.Button(g, r, opts[i], FS, r.Contains(mouse), i == sel, S);
            int k = i; AddClick(r, delegate { set(k); });
        }
        return y + ((opts.Length + perRow - 1) / perRow) * P(38) + P(6);
    }

    int Toggle(Graphics g, int y, string label, bool on, Action<bool> set)
    {
        var r = new Rectangle(P(10), y, ClientSize.Width - P(20), P(34));
        Widgets.Toggle(g, r, label, on, F, S, r.Contains(mouse));
        AddClick(r, delegate { set(!on); });
        return y + P(36);
    }

    int Stepper(Graphics g, int y, string label, string value, Action minus, Action plus)
    {
        int pad = P(18), w = ClientSize.Width;
        UI.Str(g, label, F, new RectangleF(pad, y, w - P(170), P(32)), Theme.Text, StringAlignment.Near);
        var m = new Rectangle(w - pad - P(120), y + P(1), P(30), P(30)); var p = new Rectangle(w - pad - P(30), y + P(1), P(30), P(30));
        Widgets.Button(g, m, "−", FB, m.Contains(mouse), false, S); Widgets.Button(g, p, "+", FB, p.Contains(mouse), false, S);
        UI.Str(g, value, FS, new RectangleF(m.Right, y, p.X - m.Right, P(32)), Theme.Accent, StringAlignment.Center);
        AddClick(m, minus); AddClick(p, plus);
        return y + P(38);
    }

    int LinkRow(Graphics g, int y, string text, Action a)
    {
        var r = new Rectangle(P(18), y, ClientSize.Width - P(36), P(26));
        Link(g, r, text, mouse, StringAlignment.Near); AddClick(r, a);
        return y + P(28);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e); clicks.Clear();
        mouse = PointToClient(Cursor.Position);
        int pad = P(18), w = ClientSize.Width, y = P(12);
        UI.Str(g, L.T("Ajustes de Mosaico", "Mosaico settings"), FB, new RectangleF(pad, y, w, P(28)), Theme.Text, StringAlignment.Near);
        y += P(36);
        var tabs = Tabs; int tw = (w - 2 * P(10)) / tabs.Length;
        for (int i = 0; i < tabs.Length; i++)
        {
            var r = new Rectangle(P(10) + i * tw, y, tw, P(30));
            UI.Str(g, tabs[i], i == tab ? FB : FS, r, i == tab ? Theme.Accent : r.Contains(mouse) ? Theme.Text : Theme.Muted, StringAlignment.Center);
            if (i == tab) UI.Round(g, new RectangleF(r.X + tw / 2f - P(14), r.Bottom - P(3), P(28), P(3)), P(1.5f), Theme.Accent);
            int k = i; AddClick(r, delegate { tab = k; Invalidate(); });
        }
        y += P(38); Sep(g, y, P(10)); y += P(12);

        switch (tab)
        {
            case 0:
                y = Label(g, y, L.T("Tema", "Theme"));
                y = Choice(g, y, Theme.All.Select(t => t.Name).ToArray(), Array.FindIndex(Theme.All, t => t.Name == Config.ThemeName), i => { Config.ThemeName = Theme.All[i].Name; Config.Accent = ""; Changed(true); }, 3);
                y = Label(g, y, L.T("Acento", "Accent"));
                {
                    var t = Theme.Find(Config.ThemeName);
                    string[] acc = { "", t.Accent2, "#1dd3a0", "#7aa2f7", "#e0af68", "#bb9af7", "#f7768e" };
                    int sw = (w - 2 * pad - 6 * P(6)) / 7;
                    for (int i = 0; i < acc.Length; i++)
                    {
                        var r = new Rectangle(pad + i * (sw + P(6)), y, sw, P(30));
                        var c = ColorTranslator.FromHtml(acc[i] == "" ? t.Accent : acc[i]);
                        bool on = acc[i] == "" ? Config.Accent == "" : string.Equals(Config.Accent, acc[i], StringComparison.OrdinalIgnoreCase);
                        UI.Round(g, r, P(7), on || r.Contains(mouse) ? Theme.Sel : Theme.Pill);
                        using (var b = new SolidBrush(c)) g.FillEllipse(b, r.X + r.Width / 2f - P(7), r.Y + r.Height / 2f - P(7), P(14), P(14));
                        if (on) using (var p = new Pen(Theme.Text, 1.5f * S)) g.DrawEllipse(p, r.X + r.Width / 2f - P(10), r.Y + r.Height / 2f - P(10), P(20), P(20));
                        string v = acc[i]; AddClick(r, delegate { Config.Accent = v; Changed(true); });
                    }
                    y += P(40);
                }
                y = Label(g, y, L.T("Fondo de pantalla", "Wallpaper"));
                y = Choice(g, y, Enumerable.Range(0, Wallpaper.StyleCount).Select(Wallpaper.StyleName).ToArray(), Config.WallpaperStyle, i => { Config.WallpaperStyle = i; Changed(true); }, 5);
                y = Label(g, y, L.T("Esquinas de las ventanas", "Window corners"));
                y = Choice(g, y, L.En ? new[] { "System", "Square", "Round", "Small" } : new[] { "Sistema", "Rectas", "Redondas", "Pequeñas" }, Config.Corners, i => { Config.Corners = i; Changed(false); }, 4);
                y = Stepper(g, y, L.T("Grosor del borde activo", "Active border width"), Config.BorderWidth + " px", delegate { Config.BorderWidth = Math.Max(1, Config.BorderWidth - 1); Changed(false); }, delegate { Config.BorderWidth = Math.Min(4, Config.BorderWidth + 1); Changed(false); });
                y = Toggle(g, y, L.T("Fondo también en la pantalla de bloqueo", "Also use it on the lock screen"), Config.LockScreen, v => { Config.LockScreen = v; Changed(true); });
                break;
            case 1:
                y = Label(g, y, L.T("Diseño de este escritorio", "Layout of this desktop"));
                y = Choice(g, y, Enumerable.Range(0, Config.LayoutCount).Select(Config.LayoutName).ToArray(), Config.LayoutFor(Shell.Ws.Current), i => { Config.SetLayout(Shell.Ws.Current, i); Changed(false); }, 4);
                y = Stepper(g, y, L.T("Separación entre ventanas", "Gap between windows"), Config.Gap + " px", delegate { Config.Gap = Math.Max(0, Config.Gap - 2); Changed(false); }, delegate { Config.Gap = Math.Min(40, Config.Gap + 2); Changed(false); });
                y = Stepper(g, y, L.T("Ancho de la principal", "Master width"), (int)Math.Round(Config.Ratio * 100) + " %", delegate { Config.Ratio = Math.Max(0.25, Math.Round(Config.Ratio - 0.05, 2)); Changed(false); }, delegate { Config.Ratio = Math.Min(0.8, Math.Round(Config.Ratio + 0.05, 2)); Changed(false); });
                y = Toggle(g, y, L.T("Mosaico automático", "Automatic tiling"), Config.AutoTile, v => { Config.AutoTile = v; Changed(false); });
                y = Toggle(g, y, L.T("Sin separación con una sola ventana", "No gaps with a single window"), Config.SmartGaps, v => { Config.SmartGaps = v; Changed(false); });
                y = Toggle(g, y, L.T("Animar al reordenar", "Animate tiling"), Config.Animations, v => { Config.Animations = v; Changed(false); });
                y = Toggle(g, y, L.T("Atenuar ventanas inactivas", "Dim inactive windows"), Config.DimInactive, v => { Config.DimInactive = v; Changed(false); });
                if (Config.DimInactive)
                    y = Stepper(g, y, L.T("Intensidad", "Amount"), Config.DimAmount + " %", delegate { Config.DimAmount = Math.Max(5, Config.DimAmount - 5); Changed(false); }, delegate { Config.DimAmount = Math.Min(70, Config.DimAmount + 5); Changed(false); });
                y = LinkRow(g, y, L.T("Editar reglas de apps (flotar / escritorio) ›", "Edit app rules (float / desktop) ›"), delegate { Hide(); UI.Open(Rules.FilePath); });
                break;
            case 2:
                y = Label(g, y, L.T("Posición", "Position"));
                y = Choice(g, y, L.En ? new[] { "Top", "Bottom" } : new[] { "Arriba", "Abajo" }, Config.BarPosition, i => { Config.BarPosition = i; Changed(false); }, 2);
                y = Toggle(g, y, L.T("Barra flotante (separada del borde)", "Floating bar"), Config.BarFloating, v => { Config.BarFloating = v; Changed(false); });
                y = Toggle(g, y, L.T("Ocultar hasta acercar el ratón", "Auto-hide until the mouse is near"), Config.BarAutoHide, v => { Config.BarAutoHide = v; Changed(false); });
                y = Stepper(g, y, L.T("Transparencia", "Transparency"), Config.BarTransparency + " %", delegate { Config.BarTransparency = Math.Max(0, Config.BarTransparency - 5); Changed(false); }, delegate { Config.BarTransparency = Math.Min(40, Config.BarTransparency + 5); Changed(false); });
                y = Toggle(g, y, L.T("Gráficas de CPU y RAM", "CPU and RAM graphs"), Config.Sparklines, v => { Config.Sparklines = v; Changed(false); });
                y = Label(g, y, L.T("Módulos (clic para mostrar u ocultar)", "Modules (click to show or hide)"));
                {
                    string[] opt = { "musica", "cpu", "ram", "disco", "velocidad", "red", "bluetooth", "teclado", "bateria", "volumen", "panel", "titulo", "diseno", "apps", "bandeja" };
                    string[] es = { "Música", "CPU", "RAM", "Disco", "Velocidad", "Red", "Bluetooth", "Teclado", "Batería", "Volumen", "Panel", "Título", "Diseño", "Apps", "Bandeja" };
                    string[] en = { "Music", "CPU", "RAM", "Disk", "Net speed", "Network", "Bluetooth", "Keyboard", "Battery", "Volume", "Panel", "Title", "Layout", "Apps", "Tray" };
                    int bw = (w - 2 * pad - 3 * P(6)) / 4;
                    for (int i = 0; i < opt.Length; i++)
                    {
                        var r = new Rectangle(pad + (i % 4) * (bw + P(6)), y + (i / 4) * P(36), bw, P(30));
                        Widgets.Button(g, r, L.En ? en[i] : es[i], FS, r.Contains(mouse), Config.HasModule(opt[i]), S);
                        string m = opt[i]; AddClick(r, delegate { Config.ToggleModule(m); Changed(false); });
                    }
                    y += ((opt.Length + 3) / 4) * P(36) + P(6);
                }
                y = LinkRow(g, y, L.T("Orden de los módulos: editar ajustes.ini ›", "Module order: edit ajustes.ini ›"), delegate { Hide(); UI.Open(Config.FilePath); });
                break;
            case 3:
                y = Stepper(g, y, L.T("Número de escritorios", "Number of desktops"), Config.Workspaces.ToString(), delegate { Config.Workspaces = Math.Max(1, Config.Workspaces - 1); Changed(false); }, delegate { Config.Workspaces = Math.Min(9, Config.Workspaces + 1); Changed(false); });
                y = Label(g, y, L.T("Transición al cambiar", "Switch transition"));
                y = Choice(g, y, L.En ? new[] { "None", "Fade", "Slide" } : new[] { "Ninguna", "Fundido", "Deslizar" }, Config.Transition, i => { Config.Transition = i; Changed(false); }, 3);
                y = Toggle(g, y, L.T("Un fondo distinto en cada escritorio", "A different wallpaper per desktop"), Config.WallpaperPerWs, v => { Config.WallpaperPerWs = v; Changed(true); });
                y = Toggle(g, y, L.T("Avisos al cambiar de escritorio o diseño", "Show a hint when switching"), Config.Osd, v => { Config.Osd = v; Changed(false); });
                y = Label(g, y, L.T("Nombres (en ajustes.ini, separados por comas): ", "Names (in ajustes.ini, comma separated): ") + (Config.WsNames.Length > 0 ? Config.WsNames : "—"));
                y = LinkRow(g, y, L.T("Editar nombres de escritorios ›", "Edit desktop names ›"), delegate { Hide(); UI.Open(Config.FilePath); });
                break;
            default:
                y = Toggle(g, y, L.T("Ocultar la barra de Windows", "Hide the Windows taskbar"), Config.HideTaskbar, v => { Config.HideTaskbar = v; Changed(false); });
                y = Toggle(g, y, L.T("Ocultar barra en pantalla completa", "Hide bar in fullscreen"), Config.HideOnFullscreen, v => { Config.HideOnFullscreen = v; Changed(false); });
                y = Toggle(g, y, L.T("Indicador propio de volumen (teclas)", "Own volume indicator (keys)"), Config.VolumeOsd, v => { Config.VolumeOsd = v; Changed(false); });
                y = Toggle(g, y, L.T("Arrancar en modo sesión", "Start in session mode"), Config.SessionAtStart, v => { Config.SessionAtStart = v; Changed(false); });
                y = Toggle(g, y, L.T("Notificaciones con el estilo de Mosaico", "Mosaico-styled notifications"), Config.Notifications, v => { Config.Notifications = v; Changed(false); });
                y = LinkRow(g, y, L.T("Activar \"No molestar\" en Windows (evita avisos dobles) ›", "Turn on Windows \"Do not disturb\" (avoids double popups) ›"), delegate { Hide(); UI.Open("ms-settings:notifications"); });
                y = Toggle(g, y, L.T("Gestos de 3 dedos en el panel táctil", "3-finger touchpad gestures"), Config.Gestures, v => { Config.Gestures = v; Changed(false); });
                y = LinkRow(g, y, L.T("Poner en \"Nada\" los gestos de 3 dedos de Windows ›", "Set Windows 3-finger gestures to \"Nothing\" ›"), delegate { Hide(); UI.Open("ms-settings:devices-touchpad"); });
                y = Label(g, y, L.T("Idioma", "Language"));
                y = Choice(g, y, new[] { "Español", "English" }, Config.Language == "en" ? 1 : 0, i => { Config.Language = i == 1 ? "en" : "es"; Config.Save(); Shell.Restart(); }, 2);
                y = LinkRow(g, y, L.T("Editar atajos de teclado ›", "Edit keyboard shortcuts ›"), delegate { Hide(); UI.Open(KeyBinds.FilePath); });
                y = LinkRow(g, y, L.T("Editar comandos del lanzador ›", "Edit launcher commands ›"), delegate { Hide(); UI.Open(Commands.FilePath); });
                y = LinkRow(g, y, L.T("Exportar configuración… ›", "Export configuration… ›"), delegate { Hide(); Shell.ExportConfig(); });
                y = LinkRow(g, y, L.T("Importar configuración… ›", "Import configuration… ›"), delegate { Hide(); Shell.ImportConfig(); });
                y = LinkRow(g, y, L.T("Abrir registro de errores ›", "Open error log ›"), delegate { Hide(); if (File.Exists(Log.FilePath)) UI.Open(Log.FilePath); else Shell.Osd(L.T("Sin errores registrados", "No errors logged"), -1); });
                y = LinkRow(g, y, L.T("Abrir carpeta de Mosaico ›", "Open Mosaico folder ›"), delegate { Hide(); UI.Open(Config.Dir); });
                break;
        }
        int h = y + P(10);
        if (Height != h) { Height = h; Relocate(new Rectangle(Left, Top, Width, 1)); }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); foreach (var c in clicks.ToList()) if (c.Key.Contains(e.Location)) { c.Value(); Invalidate(); return; } }
}

// ---------------- Indicador en pantalla (volumen, brillo, escritorio, avisos) ----------------
class Osd : Form
{
    readonly Timer hide = new Timer { Interval = 1300 };
    readonly Anim anim = new Anim();
    string text = ""; int pct = -1;
    readonly Font f;
    readonly float S;

    public Osd()
    {
        S = Shell.S; f = Fonts.Make(10f, FontStyle.Bold);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
        hide.Tick += delegate { hide.Stop(); anim.Start(200, p => Opacity = 1 - p, delegate { Hide(); }); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x20 | 0x08000000; return cp; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, 2); }

    public void Show(string t, int p)
    {
        text = t; pct = p; BackColor = Theme.Surface;
        int w = (int)((p >= 0 ? 300 : 40) * S), h = (int)(48 * S);
        using (var g = CreateGraphics()) w = Math.Max(w, (int)g.MeasureString(t, f).Width + (int)(40 * S) + (p >= 0 ? (int)(160 * S) : 0));
        var a = Screen.PrimaryScreen.WorkingArea;
        Bounds = new Rectangle(a.X + (a.Width - w) / 2, Config.BarPosition == 1 ? a.Y + (int)(40 * S) : a.Bottom - h - (int)(60 * S), w, h);
        anim.Stop(); Opacity = 0.96;
        if (!Visible) Show();
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        Invalidate(); hide.Stop(); hide.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Surface);
        float pad = 20 * S;
        if (pct >= 0)
        {
            UI.Str(g, text, f, new RectangleF(pad, 0, Width * 0.45f, Height), Theme.Text, StringAlignment.Near);
            var t = new RectangleF(Width * 0.45f, Height / 2f - 3 * S, Width * 0.55f - pad, 6 * S);
            UI.Round(g, t, 3 * S, Theme.Line);
            if (pct > 0) UI.Round(g, new RectangleF(t.X, t.Y, Math.Max(6 * S, t.Width * pct / 100f), t.Height), 3 * S, Theme.Accent);
        }
        else UI.Str(g, text, f, new RectangleF(0, 0, Width, Height), Theme.Text, StringAlignment.Center);
    }
}

// ---------------- Hoja de atajos ----------------
class CheatSheet : Form
{
    readonly Font f, fb, fh; readonly float S;

    public CheatSheet()
    {
        S = Shell.S; f = Fonts.Make(9f); fb = Fonts.Make(9f, FontStyle.Bold); fh = Fonts.Make(14f, FontStyle.Bold);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; KeyPreview = true;
        Deactivate += delegate { Hide(); };
        KeyDown += delegate { Hide(); };
        MouseClick += delegate { Hide(); };
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, 2); Native.Border(Handle, Native.ColorRef(Theme.Accent)); }

    static readonly string[][] Groups =
    {
        new[] { "General|General", "lanzador", "terminal", "terminal_admin", "panel_rapido", "ajustes", "atajos", "captura", "bloquear", "sesion" },
        new[] { "Ventanas|Windows", "cerrar", "flotante", "pantalla_completa", "fijar", "principal", "mosaico", "diseno_siguiente", "ensanchar", "estrechar" },
        new[] { "Foco y movimiento|Focus and move", "foco_izquierda", "foco_abajo", "foco_arriba", "foco_derecha", "mover_izquierda", "mover_abajo", "mover_arriba", "mover_derecha" },
        new[] { "Escritorios|Desktops", "escritorio_1", "mover_a_1", "escritorio_siguiente", "escritorio_anterior", "vista_general", "cajon", "al_cajon" },
        new[] { "Lanzador|Launcher", "ventanas", "archivos", "emoji", "portapapeles" },
        new[] { "Menús|Menus", "menu_wifi", "menu_volumen", "menu_bateria", "menu_calendario", "menu_bluetooth" }
    };

    public static string Describe(string a)
    {
        var d = new Dictionary<string, string[]>
        {
            { "lanzador", new[] { "Lanzador", "Launcher" } }, { "terminal", new[] { "Terminal", "Terminal" } }, { "terminal_admin", new[] { "Terminal (admin)", "Terminal (admin)" } },
            { "panel_rapido", new[] { "Panel rápido", "Quick panel" } }, { "ajustes", new[] { "Ajustes", "Settings" } }, { "atajos", new[] { "Esta ayuda", "This help" } },
            { "captura", new[] { "Captura de pantalla", "Screenshot" } }, { "bloquear", new[] { "Bloquear", "Lock" } }, { "sesion", new[] { "Entrar / salir del modo sesión", "Enter / leave session mode" } }, { "cerrar", new[] { "Cerrar ventana", "Close window" } },
            { "flotante", new[] { "Flotante / mosaico", "Float / tile" } }, { "pantalla_completa", new[] { "Pantalla completa", "Fullscreen" } }, { "fijar", new[] { "Fijar encima", "Pin on top" } },
            { "principal", new[] { "Hacer principal", "Make master" } }, { "mosaico", new[] { "Reordenar", "Re-tile" } }, { "diseno_siguiente", new[] { "Cambiar diseño", "Next layout" } },
            { "ensanchar", new[] { "Ensanchar principal", "Grow master" } }, { "estrechar", new[] { "Estrechar principal", "Shrink master" } },
            { "foco_izquierda", new[] { "Foco ←", "Focus ←" } }, { "foco_abajo", new[] { "Foco ↓", "Focus ↓" } }, { "foco_arriba", new[] { "Foco ↑", "Focus ↑" } }, { "foco_derecha", new[] { "Foco →", "Focus →" } },
            { "mover_izquierda", new[] { "Mover ←", "Move ←" } }, { "mover_abajo", new[] { "Mover ↓", "Move ↓" } }, { "mover_arriba", new[] { "Mover ↑", "Move ↑" } }, { "mover_derecha", new[] { "Mover →", "Move →" } },
            { "escritorio_1", new[] { "Ir a escritorio 1…9", "Go to desktop 1…9" } }, { "mover_a_1", new[] { "Mover a escritorio 1…9", "Move to desktop 1…9" } },
            { "escritorio_siguiente", new[] { "Escritorio siguiente", "Next desktop" } }, { "escritorio_anterior", new[] { "Escritorio anterior", "Previous desktop" } },
            { "vista_general", new[] { "Vista general", "Overview" } }, { "cajon", new[] { "Mostrar cajón", "Toggle scratchpad" } }, { "al_cajon", new[] { "Enviar al cajón", "Send to scratchpad" } },
            { "ventanas", new[] { "Cambiar de ventana", "Switch window" } }, { "archivos", new[] { "Buscar archivos", "Find files" } }, { "emoji", new[] { "Emojis", "Emoji" } },
            { "portapapeles", new[] { "Portapapeles", "Clipboard" } }, { "menu_wifi", new[] { "Wi-Fi", "Wi-Fi" } }, { "menu_volumen", new[] { "Volumen", "Volume" } },
            { "menu_bateria", new[] { "Batería", "Battery" } }, { "menu_calendario", new[] { "Calendario", "Calendar" } }, { "menu_bluetooth", new[] { "Bluetooth", "Bluetooth" } }
        };
        string[] v; return d.TryGetValue(a, out v) ? (L.En ? v[1] : v[0]) : a;
    }

    public void ShowSheet()
    {
        BackColor = Theme.Surface;
        var a = Screen.PrimaryScreen.WorkingArea;
        int w = Math.Min(a.Width - (int)(80 * S), (int)(1000 * S)), h = Math.Min(a.Height - (int)(80 * S), (int)(620 * S));
        Bounds = new Rectangle(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        Show(); Activate(); Native.ForceForeground(Handle); Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Surface);
        float pad = 28 * S, colW = (Width - pad * 2) / 3f, y0 = 70 * S;
        UI.Str(g, L.T("Atajos de teclado", "Keyboard shortcuts"), fh, new RectangleF(pad, 18 * S, Width, 36 * S), Theme.Text, StringAlignment.Near);
        UI.Str(g, L.T("Super = tecla Windows · cualquier tecla para cerrar", "Super = Windows key · press any key to close"), f, new RectangleF(pad, 18 * S, Width - pad * 2, 36 * S), Theme.Muted, StringAlignment.Far);
        float[] colY = { y0, y0, y0 };
        for (int gi = 0; gi < Groups.Length; gi++)
        {
            int col = gi % 3; float x = pad + col * colW, y = colY[col];
            var name = Groups[gi][0].Split('|');
            UI.Str(g, L.En ? name[1] : name[0], fb, new RectangleF(x, y, colW, 24 * S), Theme.Accent, StringAlignment.Near);
            y += 28 * S;
            foreach (var act in Groups[gi].Skip(1))
            {
                var b = KeyBinds.For(act);
                string keys = act == "lanzador" && KeyBinds.SuperAlone == "lanzador" ? "Super" : (b.Count > 0 ? KeyBinds.Describe(b[0]) : "—");
                UI.Str(g, Describe(act), f, new RectangleF(x, y, colW * 0.5f, 22 * S), Theme.Text, StringAlignment.Near);
                UI.Str(g, keys, f, new RectangleF(x + colW * 0.48f, y, colW * 0.5f, 22 * S), Theme.Muted, StringAlignment.Near);
                y += 23 * S;
            }
            colY[col] = y + 16 * S;
        }
    }
}

// ---------------- Vista general de escritorios ----------------
class Overview : Form
{
    readonly float S; readonly Font f, fb;
    readonly List<IntPtr> thumbs = new List<IntPtr>();
    readonly List<KeyValuePair<Rectangle, int>> cards = new List<KeyValuePair<Rectangle, int>>();
    readonly List<KeyValuePair<Rectangle, IntPtr>> wins = new List<KeyValuePair<Rectangle, IntPtr>>();

    public Overview()
    {
        S = Shell.S; f = Fonts.Make(8.5f); fb = Fonts.Make(10f, FontStyle.Bold);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; KeyPreview = true;
        Deactivate += delegate { Close2(); };
        KeyDown += delegate (object s, KeyEventArgs k)
        {
            if (k.KeyCode == Keys.Escape) Close2();
            else if (k.KeyCode >= Keys.D1 && k.KeyCode <= Keys.D9) { Close2(); Shell.SwitchTo(k.KeyCode - Keys.D0); }
        };
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }

    public void Open()
    {
        BackColor = Theme.Bg1;
        Bounds = Screen.PrimaryScreen.Bounds;
        Opacity = 1;
        Show(); Activate(); Native.ForceForeground(Handle);
        Layout2();
    }

    public void Close2() { ClearThumbs(); Hide(); }

    void ClearThumbs() { foreach (var t in thumbs) Native.DwmUnregisterThumbnail(t); thumbs.Clear(); }

    void Layout2()
    {
        ClearThumbs(); cards.Clear(); wins.Clear();
        int n = Config.Workspaces, cols = n <= 3 ? n : n <= 6 ? 3 : 5, rows = (n + cols - 1) / cols;
        float pad = 40 * S, gap = 22 * S, top = 80 * S;
        float cw = (Width - pad * 2 - gap * (cols - 1)) / cols, chMax = (Height - top - pad - gap * (rows - 1)) / rows;
        float ch = Math.Min(chMax, cw * Height / (float)Width + 30 * S);
        var area = Screen.PrimaryScreen.WorkingArea;
        for (int i = 0; i < n; i++)
        {
            int ws = i + 1;
            var r = Rectangle.Round(new RectangleF(pad + (i % cols) * (cw + gap), top + (i / cols) * (ch + gap), cw, ch));
            cards.Add(new KeyValuePair<Rectangle, int>(r, ws));
            if (ws == Shell.Ws.Current)
            {
                var inner = new Rectangle(r.X + (int)(8 * S), r.Y + (int)(32 * S), r.Width - (int)(16 * S), r.Height - (int)(40 * S));
                float sx = inner.Width / (float)area.Width, sy = inner.Height / (float)area.Height, sc = Math.Min(sx, sy);
                foreach (var h in Shell.Ws.CurrentApps().Where(x => !Native.IsIconic(x)))
                {
                    var fr = Native.Frame(h);
                    var dst = new Rectangle(inner.X + (int)((fr.X - area.X) * sc), inner.Y + (int)((fr.Y - area.Y) * sc), (int)(fr.Width * sc), (int)(fr.Height * sc));
                    IntPtr t;
                    if (Native.DwmRegisterThumbnail(Handle, h, out t) == 0)
                    {
                        var p = new DWM_THUMBNAIL_PROPERTIES { dwFlags = 0x1 | 0x4 | 0x8 | 0x10, rcDestination = new RECT { Left = dst.Left, Top = dst.Top, Right = dst.Right, Bottom = dst.Bottom }, opacity = 255, fVisible = true, fSourceClientAreaOnly = false };
                        Native.DwmUpdateThumbnailProperties(t, ref p);
                        thumbs.Add(t);
                    }
                    wins.Add(new KeyValuePair<Rectangle, IntPtr>(dst, h));
                }
            }
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Bg1);
        var mouse = PointToClient(Cursor.Position);
        UI.Str(g, L.T("Escritorios", "Desktops"), fb, new RectangleF(40 * S, 24 * S, Width, 36 * S), Theme.Text, StringAlignment.Near);
        UI.Str(g, L.T("clic o número para ir · Esc para cerrar", "click or number to switch · Esc to close"), f, new RectangleF(40 * S, 24 * S, Width - 80 * S, 36 * S), Theme.Muted, StringAlignment.Far);
        foreach (var c in cards)
        {
            bool cur = c.Value == Shell.Ws.Current, hot = c.Key.Contains(mouse);
            UI.Round(g, c.Key, 12 * S, hot ? Theme.Sel : Theme.Surface);
            if (cur) using (var p = new Pen(Theme.Accent, 2 * S)) using (var path = UI.RoundPath(c.Key, 12 * S)) g.DrawPath(p, path);
            UI.Str(g, c.Value + "  " + (Config.WsName(c.Value) != c.Value.ToString() ? Config.WsName(c.Value) : ""), fb, new RectangleF(c.Key.X + 12 * S, c.Key.Y + 4 * S, c.Key.Width, 26 * S), cur ? Theme.Accent : Theme.Text, StringAlignment.Near);
            if (!cur)
            {
                float y = c.Key.Y + 38 * S;
                var list = Shell.Ws.AllOn(c.Value);
                if (list.Count == 0) UI.Str(g, L.T("vacío", "empty"), f, new RectangleF(c.Key.X + 14 * S, y, c.Key.Width, 22 * S), UI.Faint, StringAlignment.Near);
                foreach (var h in list.Take((int)((c.Key.Height - 46 * S) / (26 * S))))
                {
                    AppIcons.Draw(g, h, new RectangleF(c.Key.X + 14 * S, y + 2 * S, 18 * S, 18 * S), false, f);
                    UI.Str(g, Native.Title(h), f, new RectangleF(c.Key.X + 40 * S, y, c.Key.Width - 52 * S, 22 * S), Theme.Text, StringAlignment.Near);
                    y += 26 * S;
                }
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        foreach (var w in wins) if (w.Key.Contains(e.Location)) { Close2(); Native.SetForegroundWindow(w.Value); return; }
        foreach (var c in cards) if (c.Key.Contains(e.Location)) { Close2(); Shell.SwitchTo(c.Value); return; }
        Close2();
    }
}

// ---------------- Miniatura al pasar sobre una app ----------------
class ThumbPopup : Form
{
    IntPtr thumb, src;
    readonly Font f; readonly float S;

    public ThumbPopup()
    {
        S = Shell.S; f = Fonts.Make(8.5f);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x20 | 0x08000000; return cp; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, 2); Native.Border(Handle, Native.ColorRef(Theme.Line)); }

    public void ShowFor(IntPtr h, Rectangle anchor)
    {
        if (h == src && Visible) return;
        HideThumb();
        src = h; BackColor = Theme.Surface;
        int w = (int)(260 * S), titleH = (int)(28 * S), imgH = (int)(150 * S);
        bool minimized = Native.IsIconic(h);
        int ht = titleH + (minimized ? 0 : imgH + (int)(8 * S));
        var bar = Shell.BarRect(Screen.FromRectangle(anchor));
        int x = Math.Max(bar.X + (int)(6 * S), Math.Min(anchor.X + anchor.Width / 2 - w / 2, bar.Right - w - (int)(6 * S)));
        int y = Config.BarPosition == 1 ? bar.Top - ht - (int)(6 * S) : bar.Bottom + (int)(6 * S);
        Bounds = new Rectangle(x, y, w, ht);
        if (!Visible) Show();
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        if (!minimized && Native.DwmRegisterThumbnail(Handle, h, out thumb) == 0)
        {
            SIZE sz; Native.DwmQueryThumbnailSourceSize(thumb, out sz);
            float sc = Math.Min((w - 16 * S) / Math.Max(1, sz.cx), imgH / (float)Math.Max(1, sz.cy));
            int dw = (int)(sz.cx * sc), dh = (int)(sz.cy * sc), dx = (w - dw) / 2, dy = (int)(6 * S) + (imgH - dh) / 2;
            var p = new DWM_THUMBNAIL_PROPERTIES { dwFlags = 0x1 | 0x4 | 0x8 | 0x10, rcDestination = new RECT { Left = dx, Top = dy, Right = dx + dw, Bottom = dy + dh }, opacity = 255, fVisible = true, fSourceClientAreaOnly = false };
            Native.DwmUpdateThumbnailProperties(thumb, ref p);
        }
        Invalidate();
    }

    void HideThumb() { if (thumb != IntPtr.Zero) { Native.DwmUnregisterThumbnail(thumb); thumb = IntPtr.Zero; } }

    public void HidePopup() { HideThumb(); src = IntPtr.Zero; if (Visible) Hide(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.Clear(Theme.Surface);
        if (src != IntPtr.Zero) UI.Str(g, Native.Title(src), f, new RectangleF(10 * S, Height - 28 * S, Width - 20 * S, 26 * S), Theme.Text, StringAlignment.Near);
    }
}
