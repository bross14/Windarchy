// Iconos de ventanas, archivos y símbolos (con caché).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

static class AppIcons
{
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint flags, StringBuilder sb, ref uint size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, uint size, uint flags);
    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW")] static extern IntPtr SHGetFileInfoPidl(IntPtr pidl, uint attr, ref SHFILEINFO info, uint size, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, IntPtr bc, out IntPtr pidl, uint sfgaoIn, out uint sfgaoOut);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);

    static readonly Dictionary<IntPtr, Bitmap> cache = new Dictionary<IntPtr, Bitmap>();
    static readonly Dictionary<string, Bitmap> fileCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

    public static Bitmap Get(IntPtr h)
    {
        Bitmap b;
        if (cache.TryGetValue(h, out b)) return b;
        b = Load(h); cache[h] = b; return b;
    }

    public static void Purge(ICollection<IntPtr> alive)
    {
        foreach (var k in cache.Keys.ToList())
            if (!alive.Contains(k)) { if (cache[k] != null) cache[k].Dispose(); cache.Remove(k); }
    }

    static Bitmap FromHandle(IntPtr hicon)
    {
        if (hicon == IntPtr.Zero) return null;
        try { using (var ic = Icon.FromHandle(hicon)) return ic.ToBitmap(); } catch { return null; }
    }

    static Bitmap Load(IntPtr h)
    {
        IntPtr r;
        foreach (int kind in new[] { 1, 2, 0 })
            if (SendMessageTimeout(h, 0x7F, new IntPtr(kind), IntPtr.Zero, 2, 60, out r) != IntPtr.Zero && r != IntPtr.Zero)
            { var b = FromHandle(r); if (b != null) return b; }
        foreach (int idx in new[] { -14, -34 }) { var b = FromHandle(GetClassLongPtr(h, idx)); if (b != null) return b; }
        if (Native.Class(h) == "ApplicationFrameWindow") return null;
        try
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return null;
            var sb = new StringBuilder(1024); uint size = 1024;
            bool ok = QueryFullProcessImageName(p, 0, sb, ref size);
            CloseHandle(p);
            if (!ok) return null;
            using (var ic = Icon.ExtractAssociatedIcon(sb.ToString())) return ic == null ? null : ic.ToBitmap();
        }
        catch { return null; }
    }

    public static Bitmap ForFile(string path)
    {
        Bitmap b;
        if (fileCache.TryGetValue(path, out b)) return b;
        try
        {
            var info = new SHFILEINFO(); uint size = (uint)Marshal.SizeOf(typeof(SHFILEINFO));
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))      // apps de la Tienda: shell:AppsFolder\AUMID
            {
                IntPtr pidl; uint o;
                if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out o) == 0 && pidl != IntPtr.Zero)
                { SHGetFileInfoPidl(pidl, 0, ref info, size, 0x100 | 0x8); CoTaskMemFree(pidl); }   // SHGFI_ICON | SHGFI_PIDL
            }
            else SHGetFileInfo(path, 0, ref info, size, 0x100);      // SHGFI_ICON (grande)
            if (info.hIcon != IntPtr.Zero) { using (var ic = Icon.FromHandle(info.hIcon)) b = ic.ToBitmap(); DestroyIcon(info.hIcon); }
        }
        catch { b = null; }
        if (fileCache.Count > 600) fileCache.Clear();
        fileCache[path] = b; return b;
    }

    static void Image(Graphics g, Bitmap bmp, RectangleF r, bool dim)
    {
        var old = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (!dim) g.DrawImage(bmp, r);
        else using (var ia = new ImageAttributes())
        {
            ia.SetColorMatrix(new ColorMatrix { Matrix33 = 0.4f });
            g.DrawImage(bmp, Rectangle.Round(r), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
        }
        g.InterpolationMode = old;
    }

    public static void DrawGlyph(Graphics g, string ch, RectangleF r, Font f)
    {
        using (var path = UI.RoundPath(r, r.Width / 4)) using (var b = new SolidBrush(Theme.Sel)) g.FillPath(b, path);
        using (var b = new SolidBrush(Theme.Accent))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(ch.ToUpperInvariant(), f, b, r, sf);
    }

    public static void Draw(Graphics g, IntPtr h, RectangleF r, bool dim, Font letterFont)
    {
        var bmp = Get(h);
        if (bmp == null) { string t = Native.Title(h); DrawGlyph(g, t.Length > 0 ? t.Substring(0, 1) : "?", r, letterFont); return; }
        Image(g, bmp, r, dim);
    }

    public static void DrawFile(Graphics g, string path, RectangleF r, Font letterFont)
    {
        var bmp = ForFile(path);
        if (bmp == null) { DrawGlyph(g, System.IO.Path.GetFileName(path).Substring(0, 1), r, letterFont); return; }
        Image(g, bmp, r, false);
    }
}
