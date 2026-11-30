// Gestión de ventanas: escritorios, cajón, fijadas, mosaico (7 diseños) con animación, borde y atenuación.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

class Workspaces
{
    public int Current = 1;
    public Action<IntPtr> NewWindow;
    readonly Dictionary<IntPtr, int> owner = new Dictionary<IntPtr, int>();       // 0 = cajón
    readonly Dictionary<IntPtr, long> seq = new Dictionary<IntPtr, long>();
    readonly Dictionary<IntPtr, long> born = new Dictionary<IntPtr, long>();
    readonly HashSet<IntPtr> hiddenByUs = new HashSet<IntPtr>();
    readonly HashSet<IntPtr> floating = new HashSet<IntPtr>();
    readonly HashSet<IntPtr> pinned = new HashSet<IntPtr>();
    readonly HashSet<IntPtr> fullscreen = new HashSet<IntPtr>();
    readonly uint selfPid = (uint)Process.GetCurrentProcess().Id;
    long counter;
    List<IntPtr> order = new List<IntPtr>();
    IntPtr scratchShown = IntPtr.Zero;

    static string StateFile { get { return Path.Combine(Config.Dir, "estado.txt"); } }
    static string HiddenFile { get { return Path.Combine(Config.Dir, "ocultas.txt"); } }

    bool IsAppWindow(IntPtr h)
    {
        if (!Native.IsWindowVisible(h)) return false;
        if (Native.GetWindow(h, 4) != IntPtr.Zero) return false;
        int ex = Native.GetWindowLong(h, -20);
        if ((ex & 0x80) != 0 || (ex & 0x08000000) != 0) return false;
        if (Native.GetWindowTextLength(h) == 0) return false;
        int cloaked;
        if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
        uint pid; Native.GetWindowThreadProcessId(h, out pid);
        if (pid == selfPid) return false;
        string c = Native.Class(h);
        return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "Shell_SecondaryTrayWnd" && c != "Windows.UI.Core.CoreWindow";
    }

    public void Refresh()
    {
        var list = new List<IntPtr>();
        Native.EnumWindows(delegate (IntPtr h, IntPtr l) { if (IsAppWindow(h)) list.Add(h); return true; }, IntPtr.Zero);
        var alive = new HashSet<IntPtr>(list);
        foreach (var k in owner.Keys.ToList())
        {
            if (alive.Contains(k)) continue;
            if (hiddenByUs.Contains(k) && Native.IsWindow(k)) continue;
            owner.Remove(k); seq.Remove(k); born.Remove(k); hiddenByUs.Remove(k); floating.Remove(k); pinned.Remove(k); fullscreen.Remove(k);
            if (scratchShown == k) scratchShown = IntPtr.Zero;
        }
        foreach (var h in list)
        {
            int w;
            if (!owner.TryGetValue(h, out w))
            {
                owner[h] = Current; seq[h] = ++counter; born[h] = counter;
                if (Rules.ShouldFloat(h)) { floating.Add(h); if (Rules.IsRuleFloat(h)) Center(h); }
                int target = Rules.WorkspaceFor(h);
                if (target > 0 && target <= Config.Workspaces && target != Current) { owner[h] = target; Native.ShowWindow(h, 0); hiddenByUs.Add(h); }
                if (NewWindow != null) NewWindow(h);
            }
            else if (w != Current && w != 0 && !pinned.Contains(h) && !Native.IsIconic(h))
            { owner[h] = Current; seq[h] = ++counter; hiddenByUs.Remove(h); }
        }
        order = list;
    }

    static void Center(IntPtr h)
    {
        var f = Native.Frame(h); var a = Screen.FromHandle(h).WorkingArea;
        Native.SetWindowPos(h, IntPtr.Zero, a.X + (a.Width - f.Width) / 2, a.Y + (a.Height - f.Height) / 2, 0, 0, 0x0001 | 0x0004 | 0x0010);
    }

    public void Switch(int n)
    {
        if (n == Current || n < 1 || n > 9) return;
        Refresh();
        foreach (var h in order)
        {
            int w;
            if (owner.TryGetValue(h, out w) && w == Current && !pinned.Contains(h) && !Native.IsIconic(h))
            { Native.ShowWindow(h, 0); hiddenByUs.Add(h); }
        }
        Current = n;
        IntPtr last = IntPtr.Zero;
        foreach (var h in hiddenByUs.ToList())
        {
            int w;
            if (owner.TryGetValue(h, out w) && w == n && Native.IsWindow(h))
            { Native.ShowWindow(h, 8); hiddenByUs.Remove(h); if (last == IntPtr.Zero || seq[h] > seq[last]) last = h; }
        }
        SaveHidden(); SaveState();
        if (last != IntPtr.Zero) Native.SetForegroundWindow(last);
    }

    public void MoveTo(IntPtr h, int n)
    {
        if (!owner.ContainsKey(h) || owner[h] == n) return;
        owner[h] = n; seq[h] = ++counter; pinned.Remove(h);
        if (n != Current) { Native.ShowWindow(h, 0); hiddenByUs.Add(h); }
        SaveHidden(); SaveState();
    }

    // ---- cajón (scratchpad) ----
    public void ToScratch(IntPtr h)
    {
        if (!owner.ContainsKey(h)) return;
        owner[h] = 0; floating.Add(h); pinned.Remove(h); fullscreen.Remove(h);
        Native.ShowWindow(h, 0); hiddenByUs.Add(h);
        if (scratchShown == h) scratchShown = IntPtr.Zero;
        SaveHidden(); SaveState();
    }

    public bool ToggleScratch()
    {
        if (scratchShown != IntPtr.Zero && Native.IsWindow(scratchShown) && Native.IsWindowVisible(scratchShown))
        { Native.ShowWindow(scratchShown, 0); hiddenByUs.Add(scratchShown); scratchShown = IntPtr.Zero; SaveHidden(); return true; }
        var h = owner.Where(kv => kv.Value == 0 && Native.IsWindow(kv.Key)).OrderByDescending(kv => seq[kv.Key]).Select(kv => kv.Key).FirstOrDefault();
        if (h == IntPtr.Zero) return false;
        var a = Screen.PrimaryScreen.WorkingArea;
        int w = (int)(a.Width * 0.62), ht = (int)(a.Height * 0.66);
        Native.ShowWindow(h, 9); hiddenByUs.Remove(h);
        Native.SetWindowPos(h, IntPtr.Zero, a.X + (a.Width - w) / 2, a.Y + (a.Height - ht) / 2, w, ht, 0x0040);
        Native.SetForegroundWindow(h);
        scratchShown = h; SaveHidden();
        return true;
    }

    public int ScratchCount() { return owner.Count(kv => kv.Value == 0); }

    // ---- estado de ventanas ----
    public bool IsManaged(IntPtr h) { return owner.ContainsKey(h); }
    public bool IsFloating(IntPtr h) { return floating.Contains(h); }
    public bool IsPinned(IntPtr h) { return pinned.Contains(h); }
    public bool IsFullscreen(IntPtr h) { return fullscreen.Contains(h); }
    public int WorkspaceOf(IntPtr h) { int w; return owner.TryGetValue(h, out w) ? w : -1; }
    public void ToggleFloat(IntPtr h) { if (!owner.ContainsKey(h)) return; if (!floating.Remove(h)) { floating.Add(h); Center(h); } fullscreen.Remove(h); }
    public void MakeMaster(IntPtr h) { if (seq.ContainsKey(h)) seq[h] = ++counter; }
    public int Count(int n) { int c = 0; foreach (var kv in owner) if (kv.Value == n) c++; return c; }
    public List<IntPtr> All() { return owner.Keys.ToList(); }
    public List<IntPtr> AllOn(int n) { return owner.Where(kv => kv.Value == n).Select(kv => kv.Key).OrderBy(h => born.ContainsKey(h) ? born[h] : 0).ToList(); }

    public void TogglePin(IntPtr h)
    {
        if (!owner.ContainsKey(h)) return;
        if (pinned.Remove(h)) Native.SetWindowPos(h, Native.HWND_NOTOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        else { pinned.Add(h); floating.Add(h); Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    }

    public void ToggleFullscreen(IntPtr h)
    {
        if (!owner.ContainsKey(h)) return;
        if (!fullscreen.Remove(h))
        {
            fullscreen.Add(h);
            var a = Screen.FromHandle(h).WorkingArea;
            Tiler.Place(h, a);
            Native.SetForegroundWindow(h);
        }
    }

    public void Swap(IntPtr a, IntPtr b)
    {
        if (!seq.ContainsKey(a) || !seq.ContainsKey(b)) return;
        long t = seq[a]; seq[a] = seq[b]; seq[b] = t;
    }

    public List<IntPtr> CurrentApps()
    {
        return owner.Where(kv => (kv.Value == Current || pinned.Contains(kv.Key)) && !hiddenByUs.Contains(kv.Key) && Native.IsWindow(kv.Key))
                    .Select(kv => kv.Key).OrderBy(h => born.ContainsKey(h) ? born[h] : 0).ToList();
    }

    public List<IntPtr> TileList()
    {
        return order.Where(h =>
        {
            int w;
            return owner.TryGetValue(h, out w) && w == Current && !floating.Contains(h) && !fullscreen.Contains(h) && !pinned.Contains(h) && !Native.IsIconic(h);
        }).OrderByDescending(h => seq[h]).ToList();
    }

    public void RestoreAll()
    {
        foreach (var h in hiddenByUs.ToList()) if (Native.IsWindow(h)) Native.ShowWindow(h, 8);
        foreach (var h in pinned.ToList()) if (Native.IsWindow(h)) Native.SetWindowPos(h, Native.HWND_NOTOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        hiddenByUs.Clear();
        SaveHidden();
    }

    // ---- foto del estado (modo sesión: fuera y dentro tienen escritorios propios) ----
    public class Foto
    {
        public int Current = 1; public long Counter;
        public Dictionary<IntPtr, int> Owner = new Dictionary<IntPtr, int>();
        public Dictionary<IntPtr, long> Seq = new Dictionary<IntPtr, long>(), Born = new Dictionary<IntPtr, long>();
        public HashSet<IntPtr> Hidden = new HashSet<IntPtr>(), Floating = new HashSet<IntPtr>(), Pinned = new HashSet<IntPtr>(), Fullscreen = new HashSet<IntPtr>();
        public IntPtr Scratch = IntPtr.Zero;
    }

    public List<IntPtr> HiddenByUs() { return hiddenByUs.ToList(); }

    public Foto Exportar(Func<IntPtr, bool> incluir)
    {
        Func<IntPtr, bool> ok = h => incluir == null || incluir(h);
        var f = new Foto { Current = Current, Counter = counter, Scratch = ok(scratchShown) ? scratchShown : IntPtr.Zero };
        foreach (var kv in owner) if (ok(kv.Key)) f.Owner[kv.Key] = kv.Value;
        foreach (var kv in seq) if (ok(kv.Key)) f.Seq[kv.Key] = kv.Value;
        foreach (var kv in born) if (ok(kv.Key)) f.Born[kv.Key] = kv.Value;
        foreach (var h in hiddenByUs) if (ok(h)) f.Hidden.Add(h);
        foreach (var h in floating) if (ok(h)) f.Floating.Add(h);
        foreach (var h in pinned) if (ok(h)) f.Pinned.Add(h);
        foreach (var h in fullscreen) if (ok(h)) f.Fullscreen.Add(h);
        return f;
    }

    // No guarda en disco: quien la llama decide cuándo (Guardar).
    public void Importar(Foto f)
    {
        owner.Clear(); seq.Clear(); born.Clear(); hiddenByUs.Clear(); floating.Clear(); pinned.Clear(); fullscreen.Clear();
        foreach (var kv in f.Owner) owner[kv.Key] = kv.Value;
        foreach (var kv in f.Seq) seq[kv.Key] = kv.Value;
        foreach (var kv in f.Born) born[kv.Key] = kv.Value;
        foreach (var kv in f.Owner) { if (!seq.ContainsKey(kv.Key)) seq[kv.Key] = 0; if (!born.ContainsKey(kv.Key)) born[kv.Key] = 0; }
        hiddenByUs.UnionWith(f.Hidden); floating.UnionWith(f.Floating); pinned.UnionWith(f.Pinned); fullscreen.UnionWith(f.Fullscreen);
        Current = Math.Max(1, Math.Min(9, f.Current)); counter = Math.Max(counter, f.Counter); scratchShown = f.Scratch;
        order = new List<IntPtr>();
    }

    public void Guardar() { SaveHidden(); SaveState(); }

    void SaveHidden()
    {
        try { File.WriteAllLines(HiddenFile, hiddenByUs.Select(h => h.ToInt64().ToString()).ToArray()); } catch { }
    }

    public static void RecoverHidden()
    {
        try
        {
            if (!File.Exists(HiddenFile)) return;
            foreach (var line in File.ReadAllLines(HiddenFile))
            {
                long v; if (!long.TryParse(line, out v)) continue;
                var h = new IntPtr(v);
                if (Native.IsWindow(h) && !Native.IsWindowVisible(h)) Native.ShowWindow(h, 8);
            }
            File.Delete(HiddenFile);
        }
        catch { }
    }

    // Recuerda en qué escritorio estaba cada ventana para reconstruirlo al reiniciar Mosaico.
    public void SaveState()
    {
        try
        {
            var lines = new List<string> { "actual\t" + Current };
            foreach (var kv in owner) lines.Add(kv.Key.ToInt64() + "\t" + kv.Value + "\t" + (floating.Contains(kv.Key) ? 1 : 0) + "\t" + (pinned.Contains(kv.Key) ? 1 : 0));
            File.WriteAllLines(StateFile, lines.ToArray());
        }
        catch { }
    }

    public void LoadState()
    {
        try
        {
            if (!File.Exists(StateFile)) return;
            Refresh();
            int cur = 1;
            foreach (var line in File.ReadAllLines(StateFile))
            {
                var p = line.Split('\t');
                if (p[0] == "actual") { int.TryParse(p[1], out cur); continue; }
                long v; int w; if (p.Length < 4 || !long.TryParse(p[0], out v) || !int.TryParse(p[1], out w)) continue;
                var h = new IntPtr(v);
                if (!owner.ContainsKey(h) || w > Config.Workspaces) continue;
                owner[h] = w;
                if (p[2] == "1") floating.Add(h);
                if (p[3] == "1") { pinned.Add(h); Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
            }
            Current = Math.Max(1, Math.Min(Config.Workspaces, cur));
            foreach (var kv in owner.ToList())
                if (kv.Value != Current && !pinned.Contains(kv.Key) && Native.IsWindowVisible(kv.Key)) { Native.ShowWindow(kv.Key, 0); hiddenByUs.Add(kv.Key); }
            SaveHidden();
        }
        catch (Exception e) { Log.Error("estado", e); }
    }

    // Si se reduce el número de escritorios, las ventanas de los que desaparecen van al último.
    public void ClampWorkspaces()
    {
        foreach (var kv in owner.ToList()) if (kv.Value > Config.Workspaces) MoveTo(kv.Key, Config.Workspaces);
        if (Current > Config.Workspaces) Switch(Config.Workspaces);
    }
}

// ---------------- Mosaico ----------------
static class Tiler
{
    public static Dictionary<IntPtr, Rectangle> Assigned = new Dictionary<IntPtr, Rectangle>();
    static readonly Dictionary<IntPtr, Rectangle> animFrom = new Dictionary<IntPtr, Rectangle>(), animTo = new Dictionary<IntPtr, Rectangle>();
    static readonly Timer animTimer = new Timer { Interval = 12 };
    static Stopwatch animClock;
    const int AnimMs = 150;

    static Tiler()
    {
        animTimer.Tick += delegate
        {
            double p = Math.Min(1.0, animClock.ElapsedMilliseconds / (double)AnimMs), e = 1 - Math.Pow(1 - p, 3);
            foreach (var kv in animTo.ToList())
            {
                Rectangle a = animFrom[kv.Key], b = kv.Value;
                var r = Rectangle.FromLTRB((int)(a.Left + (b.Left - a.Left) * e), (int)(a.Top + (b.Top - a.Top) * e), (int)(a.Right + (b.Right - a.Right) * e), (int)(a.Bottom + (b.Bottom - a.Bottom) * e));
                Place(kv.Key, r);
            }
            if (p >= 1) { animTimer.Stop(); animTo.Clear(); animFrom.Clear(); if (Done != null) Done(); }
        };
    }

    public static Action Done;
    public static bool Animating { get { return animTimer.Enabled; } }

    public static bool IsFullscreen(IntPtr h)
    {
        RECT r; if (!Native.GetWindowRect(h, out r)) return false;
        var b = Screen.FromHandle(h).Bounds;
        return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
    }

    // Cálculo puro de los rectángulos (también lo usan las pruebas automáticas).
    public static List<Rectangle> Compute(int n, Rectangle inner, int gap, int layout, double ratio)
    {
        var rects = new List<Rectangle>();
        if (n <= 0) return rects;
        if (n == 1 || layout == 2) { for (int i = 0; i < n; i++) rects.Add(inner); return rects; }
        switch (layout)
        {
            case 1: Split(rects, inner, n, gap, true); break;
            case 6: Split(rects, inner, n, gap, false); break;
            case 3:
                {
                    int cols = (int)Math.Ceiling(Math.Sqrt(n)), rows = (int)Math.Ceiling(n / (double)cols);
                    int rh = (inner.Height - gap * (rows - 1)) / rows, k = 0;
                    for (int r = 0; r < rows; r++)
                    {
                        int inRow = Math.Min(cols, n - k);
                        var row = new Rectangle(inner.X, inner.Y + r * (rh + gap), inner.Width, rh);
                        Split(rects, row, inRow, gap, true); k += inRow;
                    }
                    break;
                }
            case 4:
                {
                    var rest = inner;
                    for (int i = 0; i < n; i++)
                    {
                        if (i == n - 1) { rects.Add(rest); break; }
                        bool vertical = i % 2 == 0;
                        double f = i == 0 ? ratio : 0.5;
                        if (vertical)
                        {
                            int w = (int)((rest.Width - gap) * f);
                            rects.Add(new Rectangle(rest.X, rest.Y, w, rest.Height));
                            rest = new Rectangle(rest.X + w + gap, rest.Y, rest.Width - w - gap, rest.Height);
                        }
                        else
                        {
                            int h = (int)((rest.Height - gap) * f);
                            rects.Add(new Rectangle(rest.X, rest.Y, rest.Width, h));
                            rest = new Rectangle(rest.X, rest.Y + h + gap, rest.Width, rest.Height - h - gap);
                        }
                    }
                    break;
                }
            case 5:
                {
                    if (n == 2) goto default;
                    int mw = (int)(inner.Width * ratio), sw = (inner.Width - mw - 2 * gap) / 2;
                    var master = new Rectangle(inner.X + sw + gap, inner.Y, mw, inner.Height);
                    rects.Add(master);
                    int left = (n - 1 + 1) / 2, right = (n - 1) / 2;
                    Split(rects, new Rectangle(inner.X, inner.Y, sw, inner.Height), left, gap, false);
                    if (right > 0) Split(rects, new Rectangle(master.Right + gap, inner.Y, inner.Right - master.Right - gap, inner.Height), right, gap, false);
                    break;
                }
            default:
                {
                    int mw = (int)((inner.Width - gap) * ratio);
                    rects.Add(new Rectangle(inner.X, inner.Y, mw, inner.Height));
                    Split(rects, new Rectangle(inner.X + mw + gap, inner.Y, inner.Width - mw - gap, inner.Height), n - 1, gap, false);
                    break;
                }
        }
        return rects;
    }

    static void Split(List<Rectangle> rects, Rectangle r, int n, int gap, bool horizontal)
    {
        if (n <= 0) return;
        int total = (horizontal ? r.Width : r.Height) - gap * (n - 1), pos = horizontal ? r.X : r.Y;
        for (int i = 0; i < n; i++)
        {
            int size = total / n + (i < total % n ? 1 : 0);
            rects.Add(horizontal ? new Rectangle(pos, r.Y, size, r.Height) : new Rectangle(r.X, pos, r.Width, size));
            pos += size + gap;
        }
    }

    public static void Tile(List<IntPtr> wins, int layout, double ratio, int gap, Dictionary<string, Rectangle> areas)
    {
        wins = wins.Where(h => !IsFullscreen(h)).ToList();
        var targets = new Dictionary<IntPtr, Rectangle>();
        foreach (var grp in wins.GroupBy(h => Screen.FromHandle(h).DeviceName))
        {
            var list = grp.ToList();
            Rectangle area = areas.ContainsKey(grp.Key) ? areas[grp.Key] : Screen.FromHandle(list[0]).WorkingArea;
            int g = Config.SmartGaps && list.Count == 1 ? 0 : gap;
            var inner = new Rectangle(area.X + g, area.Y + g, area.Width - 2 * g, area.Height - 2 * g);
            var rects = Compute(list.Count, inner, gap, layout, ratio);
            for (int i = 0; i < list.Count; i++) targets[list[i]] = rects[i];
        }
        foreach (var kv in targets) Assigned[kv.Key] = kv.Value;
        if (Config.Animations && targets.Count > 0 && targets.Count <= 10 && layout != 2)
        {
            animFrom.Clear(); animTo.Clear();
            foreach (var kv in targets)
            {
                if (Native.IsZoomed(kv.Key)) Native.ShowWindow(kv.Key, 9);
                var cur = Native.Frame(kv.Key);
                if (cur == kv.Value) continue;
                if (cur.Width < 50 || cur.Height < 50) { Place(kv.Key, kv.Value); continue; }
                animFrom[kv.Key] = cur; animTo[kv.Key] = kv.Value;
            }
            if (animTo.Count > 0) { animClock = Stopwatch.StartNew(); animTimer.Start(); }
            else if (Done != null) Done();
        }
        else
        {
            foreach (var kv in targets) Place(kv.Key, kv.Value);
            if (Done != null) Done();
        }
    }

    public static void Place(IntPtr h, Rectangle r)
    {
        if (Native.IsZoomed(h)) Native.ShowWindow(h, 9);
        RECT wr; Native.GetWindowRect(h, out wr);
        var fr = Native.Frame(h);
        int l = fr.Left - wr.Left, t = fr.Top - wr.Top, ri = wr.Right - fr.Right, b = wr.Bottom - fr.Bottom;
        Native.SetWindowPos(h, IntPtr.Zero, r.X - l, r.Y - t, r.Width + l + ri, r.Height + t + b, 0x0004 | 0x0010 | 0x0200 | 0x4000);
    }
}

// ---------------- Borde de la ventana activa (anillo con esquinas suaves) ----------------
class FrameRing : Form
{
    IntPtr target; Rectangle last; Color lastColor; int lastWidth;

    public FrameRing()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-10, -10, 1, 1);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x20 | 0x80000 | 0x08000000; return cp; } }

    public void Follow(IntPtr h, Color c)
    {
        int w = Config.BorderWidth;
        if (h == IntPtr.Zero || w <= 1 || !Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h) || Tiler.IsFullscreen(h))
        { if (Visible) Hide(); target = IntPtr.Zero; return; }
        var f = Native.Frame(h);
        float s = DeviceDpi / 96f; int pad = (int)Math.Ceiling(w * s) + 1;
        var r = Rectangle.Inflate(f, pad, pad);
        if (target == h && r == last && c == lastColor && w == lastWidth && Visible) { ZOrder(h); return; }
        target = h; last = r; lastColor = c; lastWidth = w;
        using (var bmp = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pw = w * s, rad = Config.Corners == 1 ? 0 : (Config.Corners == 3 ? 4 : 8) * s + pw / 2;
            var rr = new RectangleF(pad - pw / 2, pad - pw / 2, f.Width + pw, f.Height + pw);
            using (var pen = new Pen(c, pw))
            {
                if (rad < 1) g.DrawRectangle(pen, rr.X, rr.Y, rr.Width, rr.Height);
                else using (var path = UI.RoundPath(rr, rad)) g.DrawPath(pen, path);
            }
            if (!Visible) Show();
            Native.PaintLayered(Handle, bmp, r.Location);
        }
        ZOrder(h);
    }

    void ZOrder(IntPtr h)
    {
        IntPtr above = Native.GetWindow(h, 3);      // GW_HWNDPREV
        if (above == Handle) return;
        Native.SetWindowPos(Handle, above == IntPtr.Zero ? IntPtr.Zero : above, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }
}

// ---------------- Atenuar ventanas inactivas ----------------
class Dimmer
{
    readonly List<Form> pool = new List<Form>();

    class Shade : Form
    {
        public Shade()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x20 | 0x80000 | 0x08000000; return cp; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, Config.Corners == 1 ? 1 : Config.Corners == 3 ? 3 : 2); }
    }

    public void Update(List<IntPtr> wins, IntPtr active)
    {
        var targets = Config.DimInactive ? wins.Where(h => h != active && Native.IsWindowVisible(h) && !Native.IsIconic(h)).ToList() : new List<IntPtr>();
        while (pool.Count < targets.Count) pool.Add(new Shade());
        for (int i = 0; i < pool.Count; i++)
        {
            var f = pool[i];
            if (i >= targets.Count) { if (f.Visible) f.Hide(); continue; }
            var h = targets[i];
            f.Opacity = Config.DimAmount / 100.0;
            f.Bounds = Native.Frame(h);
            if (!f.Visible) f.Show();
            IntPtr above = Native.GetWindow(h, 3);
            Native.SetWindowPos(f.Handle, above == IntPtr.Zero || above == f.Handle ? IntPtr.Zero : above, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
    }

    public void HideAll() { foreach (var f in pool) if (f.Visible) f.Hide(); }
}
