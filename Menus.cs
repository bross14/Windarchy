// Menús desplegables de la barra: calendario con notas, volumen/audio/música/brillo, batería y Wi-Fi.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

static class UI
{
    public static Color Faint { get { return Color.FromArgb(Theme.Light ? 150 : 120, Theme.Muted); } }

    public static GraphicsPath RoundPath(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Max(1f, rad * 2);
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Round(Graphics g, RectangleF r, float rad, Color c)
    { using (var p = RoundPath(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }

    public static void Str(Graphics g, string t, Font f, RectangleF r, Color c, StringAlignment h)
    {
        using (var b = new SolidBrush(c))
        using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = h, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(t, f, b, r, sf);
    }

    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch (Exception e) { Log.Error("abrir " + target, e); }
    }
}

class Anim
{
    Timer t; Stopwatch sw;
    public void Start(int ms, Action<double> step, Action done)
    {
        Stop();
        sw = Stopwatch.StartNew();
        var timer = new Timer { Interval = 10 };
        timer.Tick += delegate
        {
            double p = Math.Min(1.0, sw.ElapsedMilliseconds / (double)ms);
            step(1 - Math.Pow(1 - p, 3));
            if (p >= 1) { Stop(); if (done != null) done(); }
        };
        t = timer; step(0); timer.Start();
    }
    public void Stop() { if (t != null) { t.Stop(); t.Dispose(); t = null; } }
}

// Capa que cubre el escritorio un instante al cambiar de escritorio (fundido o cortina deslizante).
class FadeOverlay : Form
{
    readonly Anim anim = new Anim();
    public FadeOverlay()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; Opacity = 0;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x20 | 0x80000 | 0x08000000; return cp; } }

    public void Play(int mode, bool forward)
    {
        if (mode == 0) return;
        BackColor = Theme.Bar;
        var a = Screen.PrimaryScreen.WorkingArea;
        Bounds = a;
        if (mode == 1)
        {
            Opacity = 0.6; if (!Visible) Show();
            anim.Start(180, p => Opacity = 0.6 * (1 - p), delegate { Hide(); });
        }
        else
        {
            Opacity = 0.92; if (!Visible) Show();
            int dir = forward ? -1 : 1;
            anim.Start(230, p => { Left = a.X + (int)(dir * a.Width * p); Opacity = 0.92 * (1 - p * 0.5); }, delegate { Hide(); Left = a.X; });
        }
    }
}

class Flyout : Form
{
    readonly Anim fadeIn = new Anim();
    protected readonly float S;
    protected Font F, FB, FS, FH;

    public Flyout(int w)
    {
        S = Shell.S;
        F = Fonts.Make(9.5f); FB = Fonts.Make(9.5f, FontStyle.Bold); FS = Fonts.Make(8f); FH = Fonts.Make(22f, FontStyle.Bold);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Surface; KeyPreview = true; DoubleBuffered = true;
        Width = P(w);
        Deactivate += delegate { Hide(); };
    }

    protected int P(float v) { return (int)Math.Round(v * S); }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.Corners(Handle, 2);
        Native.Border(Handle, Native.ColorRef(Theme.Line));
    }

    public virtual void Recolor() { BackColor = Theme.Surface; if (IsHandleCreated) Native.Border(Handle, Native.ColorRef(Theme.Line)); Invalidate(); }

    protected Graphics Prep(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.Clear(Theme.Surface);
        return g;
    }

    protected virtual void BeforeShow() { }

    public void Toggle(Rectangle anchor)
    {
        if (Visible) { Hide(); return; }
        BeforeShow();
        ShowAt(anchor);
    }

    public void ShowAt(Rectangle anchor)
    {
        var sc = Screen.FromRectangle(anchor).Bounds;
        int x = anchor.X + anchor.Width / 2 - Width / 2;
        x = Math.Max(sc.X + P(8), Math.Min(x, sc.Right - Width - P(8)));
        var bar = Shell.BarRect(Screen.FromRectangle(anchor));
        int y = Config.BarPosition == 1 ? bar.Top - Height - P(6) : bar.Bottom + P(6);
        Location = new Point(x, y);
        Opacity = 0;
        Show(); Activate(); Native.ForceForeground(Handle);
        double target = 1 - Config.BarTransparency / 200.0;
        fadeIn.Start(110, p => Opacity = p * target, null);
    }

    public void Relocate(Rectangle anchor)
    {
        if (!Visible) return;
        var bar = Shell.BarRect(Screen.FromRectangle(anchor));
        if (Config.BarPosition == 1) Top = bar.Top - Height - P(6);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Hide(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected void Sep(Graphics g, int y, int pad) { using (var p = new Pen(Theme.Line)) g.DrawLine(p, pad, y, ClientSize.Width - pad, y); }

    protected void Link(Graphics g, Rectangle r, string text, Point mouse, StringAlignment al)
    { UI.Str(g, text, FS, r, r.Contains(mouse) ? Theme.Accent : Theme.Muted, al); }
}

static class Widgets
{
    public static void Slider(Graphics g, RectangleF track, int pct, bool dim, float S)
    {
        UI.Round(g, track, 3 * S, Theme.Line);
        float v = Math.Max(0, Math.Min(100, pct)) / 100f;
        Color c = dim ? Theme.Muted : Theme.Accent;
        if (v > 0) UI.Round(g, new RectangleF(track.X, track.Y, Math.Max(6 * S, track.Width * v), track.Height), 3 * S, c);
        float kx = track.X + track.Width * v, kr = 8 * S, ky = track.Y + track.Height / 2;
        using (var b = new SolidBrush(c)) g.FillEllipse(b, kx - kr, ky - kr, kr * 2, kr * 2);
        using (var b = new SolidBrush(Theme.Surface)) g.FillEllipse(b, kx - kr / 2.6f, ky - kr / 2.6f, kr / 1.3f, kr / 1.3f);
    }

    public static void Button(Graphics g, Rectangle r, string text, Font f, bool hot, bool on, float S)
    {
        UI.Round(g, r, 7 * S, on ? Theme.Accent : hot ? Theme.Sel : Theme.Pill);
        UI.Str(g, text, f, r, on ? Theme.OnAccent : Theme.Text, StringAlignment.Center);
    }

    public static void Toggle(Graphics g, Rectangle row, string text, bool on, Font f, float S, bool hot)
    {
        if (hot) UI.Round(g, row, 7 * S, Theme.Sel);
        UI.Str(g, text, f, new RectangleF(row.X + 10 * S, row.Y, row.Width - 70 * S, row.Height), Theme.Text, StringAlignment.Near);
        var sw = new RectangleF(row.Right - 50 * S, row.Y + row.Height / 2f - 9 * S, 38 * S, 18 * S);
        UI.Round(g, sw, 9 * S, on ? Theme.Accent : Theme.Line);
        float kx = on ? sw.Right - 16 * S : sw.X + 2 * S;
        using (var b = new SolidBrush(on ? Theme.OnAccent : Theme.Muted)) g.FillEllipse(b, kx, sw.Y + 2 * S, 14 * S, 14 * S);
    }

    public static float Pct(RectangleF track, int x) { return Math.Max(0, Math.Min(1, (x - track.X) / track.Width)) * 100; }

    public static void MediaGlyph(Graphics g, Rectangle r, int kind, bool playing, float s)
    {
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
        using (var b = new SolidBrush(kind == 1 ? Theme.Accent : Theme.Text))
        {
            if (kind == 1)
            {
                if (playing) { g.FillRectangle(b, cx - 5 * s, cy - 6 * s, 3.2f * s, 12 * s); g.FillRectangle(b, cx + 1.8f * s, cy - 6 * s, 3.2f * s, 12 * s); }
                else g.FillPolygon(b, new[] { new PointF(cx - 4 * s, cy - 7 * s), new PointF(cx + 6 * s, cy), new PointF(cx - 4 * s, cy + 7 * s) });
            }
            else
            {
                float d = kind == 0 ? -1 : 1;
                g.FillPolygon(b, new[] { new PointF(cx - 5 * d * s, cy - 6 * s), new PointF(cx + 3 * d * s, cy), new PointF(cx - 5 * d * s, cy + 6 * s) });
                g.FillRectangle(b, d > 0 ? cx + 3.5f * s : cx - 5.7f * s, cy - 6 * s, 2.2f * s, 12 * s);
            }
        }
    }
}

// Deslizador genérico con su acción (para menús con varios deslizadores).
class SliderHit { public RectangleF Track; public Action<int> Set; }

// ---------------- Calendario con notas ----------------
class CalendarFlyout : Flyout
{
    readonly CultureInfo ci;
    readonly Timer clock = new Timer();
    readonly TextBox note;
    DateTime month, selected;
    Rectangle prevR, nextR, todayR;
    readonly List<KeyValuePair<RectangleF, DateTime>> cells = new List<KeyValuePair<RectangleF, DateTime>>();

    public CalendarFlyout() : base(310)
    {
        ci = new CultureInfo(L.En ? "en-US" : "es-ES");
        note = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, BackColor = Theme.Pill, ForeColor = Theme.Text, Font = F, ScrollBars = ScrollBars.None };
        Controls.Add(note);
        note.TextChanged += delegate { Notes.Set(selected, note.Text); Invalidate(); };
        Height = P(540);
        clock.Interval = 1000; clock.Tick += delegate { Invalidate(new Rectangle(0, 0, Width, P(90))); };
        VisibleChanged += delegate { clock.Enabled = Visible; };
    }

    public override void Recolor() { base.Recolor(); note.BackColor = Theme.Pill; note.ForeColor = Theme.Text; }

    static string Cap(string t) { return t.Length == 0 ? t : char.ToUpper(t[0]) + t.Substring(1); }

    protected override void BeforeShow() { var n = DateTime.Today; month = new DateTime(n.Year, n.Month, 1); Select(n); }

    void Select(DateTime d)
    {
        selected = d.Date;
        note.TextChanged -= NoteChanged;
        note.Text = Notes.Get(selected);
        Invalidate();
    }
    void NoteChanged(object s, EventArgs e) { }

    void Chevron(Graphics g, Rectangle r, bool left, bool hot)
    {
        UI.Round(g, r, P(6), hot ? Theme.Sel : Theme.Pill);
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, d = P(4);
        using (var p = new Pen(Theme.Text, 1.8f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(p, left ? new[] { new PointF(cx + d / 2, cy - d), new PointF(cx - d / 2, cy), new PointF(cx + d / 2, cy + d) }
                                : new[] { new PointF(cx - d / 2, cy - d), new PointF(cx + d / 2, cy), new PointF(cx - d / 2, cy + d) });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        var now = DateTime.Now; int pad = P(18), w = ClientSize.Width;
        var mouse = PointToClient(Cursor.Position);
        UI.Str(g, now.ToString("HH:mm:ss", ci), FH, new RectangleF(pad, P(10), w - 2 * pad, P(46)), Theme.Text, StringAlignment.Near);
        UI.Str(g, Cap(now.ToString(L.En ? "dddd, MMMM d, yyyy" : "dddd, d 'de' MMMM 'de' yyyy", ci)), F, new RectangleF(pad, P(56), w - 2 * pad, P(22)), Theme.Accent, StringAlignment.Near);
        Sep(g, P(90), pad);

        int my = P(100), mh = P(30);
        UI.Str(g, Cap(month.ToString("MMMM yyyy", ci)), FB, new RectangleF(pad, my, w - 2 * pad - P(72), mh), Theme.Text, StringAlignment.Near);
        prevR = new Rectangle(w - pad - P(66), my, P(30), mh); nextR = new Rectangle(w - pad - P(30), my, P(30), mh);
        Chevron(g, prevR, true, prevR.Contains(mouse)); Chevron(g, nextR, false, nextR.Contains(mouse));

        string[] wd = L.En ? new[] { "M", "T", "W", "T", "F", "S", "S" } : new[] { "L", "M", "X", "J", "V", "S", "D" };
        int gy = my + mh + P(8); float cw = (w - 2 * pad) / 7f; int ch = P(34);
        for (int i = 0; i < 7; i++) UI.Str(g, wd[i], FS, new RectangleF(pad + i * cw, gy, cw, P(20)), i >= 5 ? UI.Faint : Theme.Muted, StringAlignment.Center);
        gy += P(22);
        int off = ((int)month.DayOfWeek + 6) % 7; var start = month.AddDays(-off);
        cells.Clear();
        for (int i = 0; i < 42; i++)
        {
            var d = start.AddDays(i);
            var r = new RectangleF(pad + (i % 7) * cw, gy + (i / 7) * ch, cw, ch);
            cells.Add(new KeyValuePair<RectangleF, DateTime>(r, d));
            bool inMonth = d.Month == month.Month, today = d.Date == DateTime.Today, sel = d.Date == selected;
            float sz = Math.Min(cw, ch) - P(6);
            var cr = new RectangleF(r.X + (cw - sz) / 2, r.Y + (ch - sz) / 2, sz, sz);
            if (today) using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, cr);
            else if (sel) using (var p = new Pen(Theme.Accent, 1.5f * S)) g.DrawEllipse(p, cr);
            else if (r.Contains(mouse)) using (var b = new SolidBrush(Theme.Sel)) g.FillEllipse(b, cr);
            UI.Str(g, d.Day.ToString(), today ? FB : F, r, today ? Theme.OnAccent : !inMonth ? UI.Faint : Theme.Text, StringAlignment.Center);
            if (Notes.Has(d)) using (var b = new SolidBrush(today ? Theme.OnAccent : Theme.Accent2)) g.FillEllipse(b, r.X + cw / 2 - P(2), cr.Bottom - P(7), P(4), P(4));
        }
        int ny = gy + 6 * ch + P(10);
        Sep(g, ny, pad);
        UI.Str(g, L.T("Nota del ", "Note for ") + selected.ToString(L.En ? "MMM d" : "d 'de' MMMM", ci), FS, new RectangleF(pad, ny + P(6), w - 2 * pad - P(90), P(22)), Theme.Muted, StringAlignment.Near);
        todayR = Rectangle.Empty;
        if (month.Year != DateTime.Today.Year || month.Month != DateTime.Today.Month || selected != DateTime.Today)
        { todayR = new Rectangle(w - pad - P(90), ny + P(6), P(90), P(22)); Link(g, todayR, L.T("volver a hoy", "back to today"), mouse, StringAlignment.Far); }
        var nb = new Rectangle(pad, ny + P(32), w - 2 * pad, P(64));
        UI.Round(g, nb, P(7), Theme.Pill);
        note.SetBounds(nb.X + P(8), nb.Y + P(6), nb.Width - P(16), nb.Height - P(12));
        if (Height != nb.Bottom + P(14)) Height = nb.Bottom + P(14);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (prevR.Contains(e.Location)) month = month.AddMonths(-1);
        else if (nextR.Contains(e.Location)) month = month.AddMonths(1);
        else if (todayR.Contains(e.Location)) BeforeShow();
        else foreach (var c in cells) if (c.Key.Contains(e.Location)) { Select(c.Value); if (c.Value.Month != month.Month) month = new DateTime(c.Value.Year, c.Value.Month, 1); break; }
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); month = month.AddMonths(e.Delta > 0 ? -1 : 1); Invalidate(); }
}

// ---------------- Volumen, salidas, apps, brillo y música ----------------
class VolumeFlyout : Flyout
{
    int pct, bright = -1; bool mute;
    List<AudioOut> outs = new List<AudioOut>(); List<AppVolume> apps = new List<AppVolume>();
    readonly List<SliderHit> sliders = new List<SliderHit>();
    readonly List<KeyValuePair<Rectangle, Action>> clicks = new List<KeyValuePair<Rectangle, Action>>();
    SliderHit drag;
    readonly Timer media = new Timer { Interval = 1500 };

    public VolumeFlyout() : base(340)
    {
        Height = P(300);
        media.Tick += delegate { NowPlaying.Poll(); Invalidate(); };
        VisibleChanged += delegate { media.Enabled = Visible; };
    }

    protected override void BeforeShow()
    {
        Audio.Get(out pct, out mute);
        bright = Brightness.Get();
        outs = AudioPlus.Outputs();
        apps = AudioPlus.Apps();
        NowPlaying.Poll();
    }

    void Push() { Shell.ShowVolume(pct, mute); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        sliders.Clear(); clicks.Clear();
        int pad = P(20), w = ClientSize.Width, y = P(12);
        var mouse = PointToClient(Cursor.Position);

        // música en reproducción
        if (NowPlaying.Available)
        {
            UI.Str(g, NowPlaying.Title, FB, new RectangleF(pad, y, w - 2 * pad, P(24)), Theme.Text, StringAlignment.Near);
            UI.Str(g, NowPlaying.Artist, FS, new RectangleF(pad, y + P(22), w - 2 * pad, P(20)), Theme.Muted, StringAlignment.Near);
            y += P(48);
            y = MediaRow(g, y, w, mouse);
            Sep(g, y, pad); y += P(10);
        }

        UI.Str(g, L.T("Volumen", "Volume"), FB, new RectangleF(pad, y, w / 2f, P(28)), Theme.Text, StringAlignment.Near);
        UI.Str(g, pct < 0 ? L.T("sin salida", "no output") : mute ? L.T("silenciado", "muted") : pct + "%", FB, new RectangleF(w / 2f, y, w / 2f - pad, P(28)), mute ? Theme.Muted : Theme.Accent, StringAlignment.Far);
        var t = new RectangleF(pad, y + P(42), w - 2 * pad, P(6));
        Widgets.Slider(g, t, pct, mute, S);
        sliders.Add(new SliderHit { Track = t, Set = v => { pct = v; Audio.Set(v); if (mute && v > 0) { Audio.SetMute(false); mute = false; } Push(); } });
        y += P(66);
        var muteR = new Rectangle(pad, y, P(140), P(30));
        Widgets.Button(g, muteR, mute ? L.T("Activar sonido", "Unmute") : L.T("Silenciar", "Mute"), FS, muteR.Contains(mouse), false, S);
        clicks.Add(new KeyValuePair<Rectangle, Action>(muteR, delegate { mute = !mute; Audio.SetMute(mute); Push(); }));
        var setR = new Rectangle(w - pad - P(120), y, P(120), P(30));
        Link(g, setR, L.T("más ajustes ›", "more settings ›"), mouse, StringAlignment.Far);
        clicks.Add(new KeyValuePair<Rectangle, Action>(setR, delegate { Hide(); UI.Open("ms-settings:sound"); }));
        y += P(42);

        if (outs.Count > 1)
        {
            Sep(g, y, pad); y += P(8);
            UI.Str(g, L.T("Salida de sonido", "Output device"), FS, new RectangleF(pad, y, w, P(20)), Theme.Muted, StringAlignment.Near); y += P(22);
            foreach (var o in outs)
            {
                var r = new Rectangle(P(10), y, w - P(20), P(30));
                if (r.Contains(mouse)) UI.Round(g, r, P(6), Theme.Sel);
                using (var b = new SolidBrush(o.Default ? Theme.Accent : Theme.Line)) g.FillEllipse(b, r.X + P(10), r.Y + r.Height / 2f - P(4), P(8), P(8));
                UI.Str(g, o.Name, o.Default ? FB : F, new RectangleF(r.X + P(26), r.Y, r.Width - P(30), r.Height), o.Default ? Theme.Accent : Theme.Text, StringAlignment.Near);
                var id = o.Id;
                clicks.Add(new KeyValuePair<Rectangle, Action>(r, delegate { AudioPlus.SetDefault(id); outs = AudioPlus.Outputs(); Audio.Get(out pct, out mute); Push(); }));
                y += P(32);
            }
            y += P(4);
        }

        if (apps.Count > 0)
        {
            Sep(g, y, pad); y += P(8);
            UI.Str(g, L.T("Volumen por aplicación", "Per-app volume"), FS, new RectangleF(pad, y, w, P(20)), Theme.Muted, StringAlignment.Near); y += P(24);
            foreach (var a in apps.Take(6))
            {
                var nameR = new Rectangle(pad, y, P(110), P(26));
                UI.Str(g, a.Name, FS, nameR, a.Mute ? Theme.Muted : Theme.Text, StringAlignment.Near);
                var at = new RectangleF(pad + P(120), y + P(10), w - 2 * pad - P(160), P(5));
                Widgets.Slider(g, at, a.Volume, a.Mute, S * 0.85f);
                UI.Str(g, a.Mute ? "×" : a.Volume + "%", FS, new RectangleF(w - pad - P(36), y, P(36), P(26)), Theme.Muted, StringAlignment.Far);
                var app = a;
                sliders.Add(new SliderHit { Track = at, Set = v => { app.Volume = v; AudioPlus.SetApp(app.Pid, v, null); Invalidate(); } });
                clicks.Add(new KeyValuePair<Rectangle, Action>(nameR, delegate { app.Mute = !app.Mute; AudioPlus.SetApp(app.Pid, -1, app.Mute); Invalidate(); }));
                y += P(30);
            }
            y += P(4);
        }

        if (bright >= 0)
        {
            Sep(g, y, pad); y += P(8);
            UI.Str(g, L.T("Brillo", "Brightness"), FB, new RectangleF(pad, y, w / 2f, P(26)), Theme.Text, StringAlignment.Near);
            UI.Str(g, bright + "%", FB, new RectangleF(w / 2f, y, w / 2f - pad, P(26)), Theme.Accent, StringAlignment.Far);
            var bt = new RectangleF(pad, y + P(38), w - 2 * pad, P(6));
            Widgets.Slider(g, bt, bright, false, S);
            sliders.Add(new SliderHit { Track = bt, Set = v => { bright = v; Brightness.Set(v); Invalidate(); } });
            y += P(60);
        }

        if (!NowPlaying.Available) { Sep(g, y, pad); y += P(10); y = MediaRow(g, y, w, mouse); }
        int h = y + P(8);
        if (Height != h) { Height = h; Relocate(new Rectangle(Left, Top, Width, 1)); }
    }

    int MediaRow(Graphics g, int y, int w, Point mouse)
    {
        int bw = P(52), bh = P(34), gap = P(12), bx = (w - (bw * 3 + gap * 2)) / 2;
        var rs = new[] { new Rectangle(bx, y, bw, bh), new Rectangle(bx + bw + gap, y, bw, bh), new Rectangle(bx + 2 * (bw + gap), y, bw, bh) };
        Action[] acts = { Media.Previous, Media.PlayPause, Media.Next };
        for (int i = 0; i < 3; i++)
        {
            UI.Round(g, rs[i], P(8), rs[i].Contains(mouse) ? Theme.Sel : Theme.Pill);
            Widgets.MediaGlyph(g, rs[i], i, NowPlaying.Playing, S);
            var act = acts[i];
            clicks.Add(new KeyValuePair<Rectangle, Action>(rs[i], delegate { act(); NowPlaying.Poll(); }));
        }
        return y + bh + P(12);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        drag = sliders.FirstOrDefault(s => RectangleF.Inflate(s.Track, P(6), P(10)).Contains(e.Location));
        if (drag != null) { Capture = true; drag.Set((int)Math.Round(Widgets.Pct(drag.Track, e.X))); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag != null) drag.Set((int)Math.Round(Widgets.Pct(drag.Track, e.X))); else Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag != null) { drag = null; Capture = false; return; }
        foreach (var c in clicks) if (c.Key.Contains(e.Location)) { c.Value(); return; }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Audio.Step(e.Delta > 0 ? 2 : -2); Audio.Get(out pct, out mute); Push();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Right || keyData == Keys.Up) { Audio.Step(2); Audio.Get(out pct, out mute); Push(); return true; }
        if (keyData == Keys.Left || keyData == Keys.Down) { Audio.Step(-2); Audio.Get(out pct, out mute); Push(); return true; }
        if (keyData == Keys.M) { mute = !mute; Audio.SetMute(mute); Push(); return true; }
        if (keyData == Keys.Space) { Media.PlayPause(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}

// ---------------- Batería ----------------
class BatteryFlyout : Flyout
{
    readonly Timer refresh = new Timer();
    int mode = -1; readonly Rectangle[] modeR = new Rectangle[3]; Rectangle setR;

    public BatteryFlyout() : base(320)
    {
        Height = P(212);
        refresh.Interval = 5000; refresh.Tick += delegate { Invalidate(); };
        VisibleChanged += delegate { refresh.Enabled = Visible; };
    }

    protected override void BeforeShow() { mode = PowerMode.Get(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        int pad = P(20), w = ClientSize.Width;
        var mouse = PointToClient(Cursor.Position);
        var ps = SystemInformation.PowerStatus;
        bool hasBat = (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && ps.BatteryLifePercent <= 1f;
        int pct = hasBat ? (int)Math.Round(ps.BatteryLifePercent * 100) : -1;
        bool ac = ps.PowerLineStatus == PowerLineStatus.Online;

        UI.Str(g, hasBat ? pct + "%" : L.T("Sin batería", "No battery"), FH, new RectangleF(pad, P(10), w - 2 * pad, P(44)), Theme.Text, StringAlignment.Near);
        string st;
        if (!hasBat) st = L.T("Conectado a la corriente", "Plugged in");
        else if (ac && pct >= 100) st = L.T("Cargada · conectado", "Charged · plugged in");
        else if (ac) st = L.T("Cargando", "Charging");
        else if (ps.BatteryLifeRemaining > 0) { var t = TimeSpan.FromSeconds(ps.BatteryLifeRemaining); st = L.T("Con batería · quedan ", "On battery · ") + (int)t.TotalHours + " h " + t.Minutes.ToString("00") + " min" + L.T("", " left"); }
        else st = L.T("Con batería", "On battery");
        UI.Str(g, st, F, new RectangleF(pad, P(54), w - 2 * pad, P(22)), Theme.Accent, StringAlignment.Near);
        if (hasBat)
        {
            var bar = new RectangleF(pad, P(86), w - 2 * pad, P(8));
            UI.Round(g, bar, P(4), Theme.Line);
            UI.Round(g, new RectangleF(bar.X, bar.Y, Math.Max(P(8), bar.Width * pct / 100f), bar.Height), P(4), pct <= 20 && !ac ? Theme.Warn : Theme.Accent);
        }
        int y = P(108);
        if (mode >= 0)
        {
            UI.Str(g, L.T("Modo de energía", "Power mode"), FS, new RectangleF(pad, y, w - 2 * pad, P(20)), Theme.Muted, StringAlignment.Near);
            y += P(24);
            int bw = (w - 2 * pad - P(12)) / 3;
            for (int i = 0; i < 3; i++)
            {
                modeR[i] = new Rectangle(pad + i * (bw + P(6)), y, bw, P(34));
                Widgets.Button(g, modeR[i], PowerMode.Name(i), FS, modeR[i].Contains(mouse), i == mode, S);
            }
            y += P(46);
        }
        setR = new Rectangle(w - pad - P(120), y, P(120), P(28));
        Link(g, setR, L.T("más ajustes ›", "more settings ›"), mouse, StringAlignment.Far);
        if (Height != y + P(36)) Height = y + P(36);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (mode >= 0) for (int i = 0; i < 3; i++) if (modeR[i].Contains(e.Location)) { if (PowerMode.Set(i)) mode = PowerMode.Get(); Invalidate(); return; }
        if (setR.Contains(e.Location)) { Hide(); UI.Open("ms-settings:batterysaver"); }
    }
}

// ---------------- Wi-Fi ----------------
class WifiFlyout : Flyout
{
    const int MaxRows = 8;
    List<Wifi.Net> nets = new List<Wifi.Net>();
    readonly List<KeyValuePair<Rectangle, Wifi.Net>> rows = new List<KeyValuePair<Rectangle, Wifi.Net>>();
    readonly List<KeyValuePair<Rectangle, Action>> clicks = new List<KeyValuePair<Rectangle, Action>>();
    readonly TextBox pwd; readonly Button go;
    readonly Timer later = new Timer();
    Wifi.Net pending, detail; uint err; string status = "", attempt; bool attemptCreated; int attemptChecks;
    Bitmap qr; string qrFor;
    Rectangle pwdBox;

    public WifiFlyout() : base(350)
    {
        pwd = new TextBox { BorderStyle = BorderStyle.None, UseSystemPasswordChar = true, BackColor = Theme.Pill, ForeColor = Theme.Text, Font = F, Visible = false };
        go = new Button { Text = L.T("Conectar", "Connect"), FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Theme.OnAccent, Font = FB, Visible = false, Cursor = Cursors.Hand };
        go.FlatAppearance.BorderSize = 0;
        go.Click += delegate { ConnectPending(); };
        pwd.KeyDown += delegate (object o, KeyEventArgs k) { if (k.KeyCode == Keys.Enter) { k.SuppressKeyPress = true; ConnectPending(); } };
        Controls.Add(pwd); Controls.Add(go);
        later.Tick += delegate { later.Stop(); Reload(); CheckAttempt(); };
        VisibleChanged += delegate { if (!Visible) { pending = null; detail = null; pwd.Text = ""; if (qr != null) { qr.Dispose(); qr = null; } } };
        Height = P(200);
    }

    public override void Recolor() { base.Recolor(); pwd.BackColor = Theme.Pill; pwd.ForeColor = Theme.Text; go.BackColor = Theme.Accent; go.ForeColor = Theme.OnAccent; }

    protected override void BeforeShow() { pending = null; detail = null; if (attempt == null) status = ""; Reload(); Wifi.Scan(); Later(3000); }
    void Later(int ms) { later.Stop(); later.Interval = ms; later.Start(); }
    void Reload() { List<Wifi.Net> l; err = Wifi.List(out l); nets = l; Invalidate(); }

    void CheckAttempt()
    {
        if (attempt == null) return;
        var c = nets.FirstOrDefault(n => n.Connected);
        if (c != null && c.Ssid == attempt) { status = L.T("Conectado a ", "Connected to ") + attempt; attempt = null; Invalidate(); return; }
        if (++attemptChecks < 3) { Later(4000); return; }
        status = L.T("No se pudo conectar a ", "Could not connect to ") + attempt + (attemptCreated ? L.T(". Revisa la contraseña.", ". Check the password.") : ".");
        if (attemptCreated) Wifi.DeleteProfile(attempt);
        attempt = null; Reload();
    }

    static void Bars(Graphics g, float x, float bottom, uint signal, Color on, float s)
    {
        int lit = signal >= 75 ? 4 : signal >= 50 ? 3 : signal >= 25 ? 2 : 1;
        for (int i = 0; i < 4; i++)
        {
            float h = (4 + i * 3) * s;
            using (var b = new SolidBrush(i < lit ? on : Theme.Line)) g.FillRectangle(b, x + i * 5 * s, bottom - h, 3 * s, h);
        }
    }

    static void Lock(Graphics g, float cx, float cy, Color c, float s)
    {
        using (var b = new SolidBrush(c)) g.FillRectangle(b, cx - 4 * s, cy - 1 * s, 8 * s, 6 * s);
        using (var p = new Pen(c, 1.5f * s)) g.DrawArc(p, cx - 2.6f * s, cy - 5.5f * s, 5.2f * s, 7 * s, 180, 180);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Prep(e);
        rows.Clear(); clicks.Clear();
        int pad = P(14), w = ClientSize.Width, y = P(12);
        var mouse = PointToClient(Cursor.Position);
        UI.Str(g, "Wi-Fi", FB, new RectangleF(pad, y, w / 2f, P(28)), Theme.Text, StringAlignment.Near);
        var refreshR = new Rectangle(w - pad - P(100), y, P(100), P(28));
        Link(g, refreshR, L.T("actualizar", "refresh"), mouse, StringAlignment.Far);
        clicks.Add(new KeyValuePair<Rectangle, Action>(refreshR, delegate { status = L.T("Buscando redes…", "Scanning…"); Wifi.Scan(); Later(3000); Invalidate(); }));
        y += P(40);

        if (nets.Count == 0)
        {
            UI.Str(g, err == 0 ? L.T("Buscando redes…", "Scanning…") : Wifi.ErrorText(err), F, new RectangleF(pad, y, w - 2 * pad, P(28)), Theme.Muted, StringAlignment.Near);
            y += P(30);
            if (err == 5)
            {
                var lr = new Rectangle(pad, y, w - 2 * pad, P(26));
                Link(g, lr, L.T("activar ubicación para ver redes ›", "turn on location to see networks ›"), mouse, StringAlignment.Near);
                clicks.Add(new KeyValuePair<Rectangle, Action>(lr, delegate { Hide(); UI.Open("ms-settings:privacy-location"); }));
                y += P(30);
            }
        }

        foreach (var n in nets.Take(MaxRows))
        {
            var r = new Rectangle(P(8), y, w - P(16), P(40));
            rows.Add(new KeyValuePair<Rectangle, Wifi.Net>(r, n));
            bool hot = r.Contains(mouse) || (pending != null && pending.Ssid == n.Ssid) || (detail != null && detail.Ssid == n.Ssid);
            if (hot) UI.Round(g, r, P(7), Theme.Sel);
            Bars(g, r.X + P(12), r.Y + r.Height / 2f + P(7), n.Signal, n.Connected ? Theme.Accent : Theme.Text, S);
            UI.Str(g, n.Ssid, n.Connected ? FB : F, new RectangleF(r.X + P(42), r.Y, r.Width - P(150), r.Height), n.Connected ? Theme.Accent : Theme.Text, StringAlignment.Near);
            var rr = new RectangleF(r.Right - P(110), r.Y, P(98), r.Height);
            if (n.Connected) UI.Str(g, L.T("conectado", "connected"), FS, rr, Theme.Accent, StringAlignment.Far);
            else if (r.Contains(mouse)) UI.Str(g, n.Secured && !n.HasProfile ? L.T("contraseña…", "password…") : L.T("conectar", "connect"), FS, rr, Theme.Accent, StringAlignment.Far);
            else if (n.HasProfile) UI.Str(g, L.T("guardada", "saved"), FS, rr, Theme.Muted, StringAlignment.Far);
            else if (n.Secured) Lock(g, r.Right - P(18), r.Y + r.Height / 2f, Theme.Muted, S);
            y += P(42);

            if (detail != null && detail.Ssid == n.Ssid)
            {
                var acts = new List<KeyValuePair<string, Action>>();
                var net = n;
                if (n.Connected) acts.Add(new KeyValuePair<string, Action>(L.T("Desconectar", "Disconnect"), delegate { Wifi.Disconnect(); status = L.T("Desconectado de ", "Disconnected from ") + net.Ssid; detail = null; Later(1500); }));
                else acts.Add(new KeyValuePair<string, Action>(L.T("Conectar", "Connect"), delegate { detail = null; StartConnect(net, null); }));
                if (n.HasProfile)
                {
                    acts.Add(new KeyValuePair<string, Action>(L.T("Contraseña", "Password"), delegate
                    {
                        string p = WifiExtra.Password(net.Profile);
                        status = p == null ? L.T("Windows no entrega esta contraseña sin permisos de administrador.", "Windows needs admin rights to show this password.") : (p.Length == 0 ? L.T("Red abierta, sin contraseña.", "Open network, no password.") : L.T("Contraseña: ", "Password: ") + p);
                    }));
                    acts.Add(new KeyValuePair<string, Action>("QR", delegate
                    {
                        string p = WifiExtra.Password(net.Profile);
                        if (p == null && net.Secured) { status = L.T("Sin la contraseña no se puede crear el QR (requiere administrador).", "The QR needs the password (admin rights required)."); return; }
                        var m = Qr.Encode(WifiExtra.QrText(net.Ssid, p, net.Secured));
                        if (qr != null) qr.Dispose();
                        qr = m == null ? null : Qr.Render(m, Math.Max(3, P(5)), Color.Black, Color.White); qrFor = net.Ssid;
                        status = qr == null ? L.T("Datos demasiado largos para el QR.", "Too long for a QR code.") : L.T("Escanéalo con el móvil para conectarte.", "Scan it with your phone to join.");
                    }));
                    acts.Add(new KeyValuePair<string, Action>(L.T("Olvidar", "Forget"), delegate
                    {
                        if (MessageBox.Show(L.T("¿Olvidar la red ", "Forget network ") + net.Ssid + "?", "Mosaico", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                        status = WifiExtra.Forget(net.Profile) ? L.T("Red olvidada: ", "Forgot: ") + net.Ssid : L.T("No se pudo olvidar la red.", "Could not forget the network.");
                        detail = null; Later(800);
                    }));
                }
                int bw = (w - P(24) - (acts.Count - 1) * P(6)) / acts.Count;
                for (int i = 0; i < acts.Count; i++)
                {
                    var br = new Rectangle(P(12) + i * (bw + P(6)), y, bw, P(30));
                    Widgets.Button(g, br, acts[i].Key, FS, br.Contains(mouse), false, S);
                    var a = acts[i].Value;
                    clicks.Add(new KeyValuePair<Rectangle, Action>(br, delegate { a(); Invalidate(); }));
                }
                y += P(38);
            }
        }

        if (qr != null && detail != null && detail.Ssid == qrFor)
        {
            int qs = Math.Min(w - 2 * pad, qr.Width);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(qr, (w - qs) / 2, y + P(4), qs, qs);
            y += qs + P(10);
        }

        if (pending != null)
        {
            UI.Str(g, L.T("Contraseña de ", "Password for ") + pending.Ssid, FS, new RectangleF(pad, y, w - 2 * pad, P(20)), Theme.Muted, StringAlignment.Near);
            pwdBox = new Rectangle(pad, y + P(24), w - 2 * pad - P(104), P(34));
            UI.Round(g, pwdBox, P(7), Theme.Pill);
            pwd.SetBounds(pwdBox.X + P(10), pwdBox.Y + (pwdBox.Height - pwd.PreferredHeight) / 2, pwdBox.Width - P(20), pwd.PreferredHeight);
            go.SetBounds(w - pad - P(96), y + P(24), P(96), P(34));
            if (!pwd.Visible) { pwd.Visible = go.Visible = true; pwd.Focus(); }
            y += P(68);
        }
        else if (pwd.Visible) pwd.Visible = go.Visible = false;

        Sep(g, y, pad);
        UI.Str(g, status, FS, new RectangleF(pad, y + P(2), w - 2 * pad - P(110), P(34)), Theme.Muted, StringAlignment.Near);
        var setR = new Rectangle(w - pad - P(110), y + P(2), P(110), P(34));
        Link(g, setR, L.T("más ajustes ›", "more settings ›"), mouse, StringAlignment.Far);
        clicks.Add(new KeyValuePair<Rectangle, Action>(setR, delegate { Hide(); UI.Open("ms-settings:network-wifi"); }));
        int h = y + P(40);
        if (Height != h) { Height = h; Relocate(new Rectangle(Left, Top, Width, 1)); }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        foreach (var c in clicks) if (c.Key.Contains(e.Location)) { c.Value(); Invalidate(); return; }
        foreach (var row in rows)
        {
            if (!row.Key.Contains(e.Location)) continue;
            var n = row.Value;
            if (e.Button == MouseButtons.Right || n.Connected) { detail = detail != null && detail.Ssid == n.Ssid ? null : n; pending = null; }
            else if (n.HasProfile || !n.Secured) { pending = null; detail = null; StartConnect(n, null); }
            else if (!Wifi.SupportsKey(n)) status = Wifi.ErrorText(Wifi.Unsupported);
            else { pending = n; detail = null; pwd.Text = ""; }
            Invalidate();
            return;
        }
    }

    void StartConnect(Wifi.Net n, string key)
    {
        bool created; uint r = Wifi.Connect(n, key, out created);
        if (r != 0) { status = Wifi.ErrorText(r); return; }
        status = L.T("Conectando a ", "Connecting to ") + n.Ssid + "…";
        attempt = n.Ssid; attemptCreated = created; attemptChecks = 0;
        Later(4000);
    }

    void ConnectPending()
    {
        if (pending == null) return;
        string key = pwd.Text; pwd.Text = "";
        if (key.Length < 8) { status = L.T("La contraseña debe tener al menos 8 caracteres.", "The password must have at least 8 characters."); Invalidate(); pwd.Focus(); return; }
        var n = pending; pending = null;
        StartConnect(n, key); Invalidate();
    }
}
