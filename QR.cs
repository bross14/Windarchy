// Generador de códigos QR (modo byte, corrección L, versiones 1–10) para compartir la red Wi-Fi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

static class Qr
{
    static readonly int[] DataCap = { 0, 19, 34, 55, 80, 108, 136, 156, 194, 232, 274 };
    static readonly int[] EcLen = { 0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18 };
    static readonly int[][] Blocks =
    {
        null, new[] { 19 }, new[] { 34 }, new[] { 55 }, new[] { 80 }, new[] { 108 },
        new[] { 68, 68 }, new[] { 78, 78 }, new[] { 97, 97 }, new[] { 116, 116 }, new[] { 68, 68, 69, 69 }
    };
    static readonly int[][] Align =
    {
        null, new int[0], new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 },
        new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 }
    };

    static readonly int[] Exp = new int[512], Log = new int[256];
    static Qr()
    {
        int x = 1;
        for (int i = 0; i < 255; i++) { Exp[i] = x; Log[x] = i; x <<= 1; if (x >= 256) x ^= 0x11D; }
        for (int i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
    }
    static int Mul(int a, int b) { return a == 0 || b == 0 ? 0 : Exp[Log[a] + Log[b]]; }

    public static byte[] ReedSolomon(byte[] data, int ec)
    {
        var gen = new List<int> { 1 };
        for (int i = 0; i < ec; i++)
        {
            int a = Exp[i]; var next = new int[gen.Count + 1];
            next[0] = gen[0];
            for (int j = 1; j < gen.Count; j++) next[j] = gen[j] ^ Mul(gen[j - 1], a);
            next[gen.Count] = Mul(gen[gen.Count - 1], a);
            gen = new List<int>(next);
        }
        var res = new int[ec];
        foreach (byte d in data)
        {
            int f = d ^ res[0];
            for (int i = 0; i < ec - 1; i++) res[i] = res[i + 1];
            res[ec - 1] = 0;
            for (int i = 0; i < ec; i++) res[i] ^= Mul(gen[i + 1], f);
        }
        var o = new byte[ec]; for (int i = 0; i < ec; i++) o[i] = (byte)res[i]; return o;
    }

    public static int FormatBits(int mask)
    {
        int data = (1 << 3) | mask, rem = data;      // ECC L = 01
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        return ((data << 10) | rem) ^ 0x5412;
    }

    // Devuelve la matriz [x, y] (true = módulo oscuro) o null si el texto no cabe.
    public static bool[,] Encode(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int ver = 0;
        for (int v = 1; v <= 10; v++) if (4 + (v < 10 ? 8 : 16) + bytes.Length * 8 <= DataCap[v] * 8) { ver = v; break; }
        if (ver == 0) return null;

        // flujo de bits
        var bits = new List<bool>();
        Action<int, int> put = (val, n) => { for (int i = n - 1; i >= 0; i--) bits.Add(((val >> i) & 1) == 1); };
        put(4, 4); put(bytes.Length, ver < 10 ? 8 : 16);
        foreach (var b in bytes) put(b, 8);
        int capBits = DataCap[ver] * 8;
        put(0, Math.Min(4, capBits - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);
        for (int pad = 0xEC; bits.Count < capBits; pad ^= 0xEC ^ 0x11) put(pad, 8);
        var data = new byte[DataCap[ver]];
        for (int i = 0; i < bits.Count; i++) if (bits[i]) data[i >> 3] |= (byte)(0x80 >> (i & 7));

        // bloques + corrección + entrelazado
        var blocks = new List<byte[]>(); var ecs = new List<byte[]>(); int pos = 0;
        foreach (int len in Blocks[ver]) { var blk = new byte[len]; Array.Copy(data, pos, blk, 0, len); pos += len; blocks.Add(blk); ecs.Add(ReedSolomon(blk, EcLen[ver])); }
        var all = new List<byte>();
        int maxLen = 0; foreach (var b in blocks) maxLen = Math.Max(maxLen, b.Length);
        for (int i = 0; i < maxLen; i++) foreach (var b in blocks) if (i < b.Length) all.Add(b[i]);
        for (int i = 0; i < EcLen[ver]; i++) foreach (var e in ecs) all.Add(e[i]);

        int size = ver * 4 + 17;
        var mod = new bool[size, size]; var fn = new bool[size, size];
        Action<int, int, bool> set = (x, y, dark) => { mod[x, y] = dark; fn[x, y] = true; };

        for (int i = 0; i < size; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        foreach (var c in new[] { new[] { 3, 3 }, new[] { size - 4, 3 }, new[] { 3, size - 4 } })
            for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
            {
                int xx = c[0] + dx, yy = c[1] + dy;
                if (xx < 0 || yy < 0 || xx >= size || yy >= size) continue;
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                set(xx, yy, dist != 2 && dist != 4);
            }
        var ap = Align[ver]; int last = ap.Length - 1;
        for (int i = 0; i < ap.Length; i++) for (int j = 0; j < ap.Length; j++)
        {
            if ((i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0)) continue;
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) set(ap[i] + dx, ap[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }
        DrawFormat(mod, fn, size, 0);
        if (ver >= 7)
        {
            int rem = ver;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int vb = (ver << 12) | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((vb >> i) & 1) == 1; int a = size - 11 + i % 3, b = i / 3;
                set(a, b, bit); set(b, a, bit);
            }
        }

        // datos en zigzag
        int idx = 0, total = all.Count * 8;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < size; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j; bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? size - 1 - vert : vert;
                    if (fn[x, y]) continue;
                    mod[x, y] = idx < total && ((all[idx >> 3] >> (7 - (idx & 7))) & 1) == 1;
                    idx++;
                }
        }

        // máscara con menor penalización
        int best = 0, bestScore = int.MaxValue;
        for (int m = 0; m < 8; m++)
        {
            ApplyMask(mod, fn, size, m); DrawFormat(mod, fn, size, m);
            int sc = Penalty(mod, size);
            if (sc < bestScore) { bestScore = sc; best = m; }
            ApplyMask(mod, fn, size, m);
        }
        ApplyMask(mod, fn, size, best); DrawFormat(mod, fn, size, best);
        return mod;
    }

    static void DrawFormat(bool[,] mod, bool[,] fn, int size, int mask)
    {
        int bits = FormatBits(mask);
        Func<int, bool> bit = i => ((bits >> i) & 1) == 1;
        Action<int, int, bool> set = (x, y, d) => { mod[x, y] = d; fn[x, y] = true; };
        for (int i = 0; i <= 5; i++) set(8, i, bit(i));
        set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8));
        for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i));
        for (int i = 0; i < 8; i++) set(size - 1 - i, 8, bit(i));
        for (int i = 8; i < 15; i++) set(8, size - 15 + i, bit(i));
        set(8, size - 8, true);
    }

    static void ApplyMask(bool[,] mod, bool[,] fn, int size, int m)
    {
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            if (fn[x, y]) continue;
            bool inv;
            switch (m)
            {
                case 0: inv = (x + y) % 2 == 0; break;
                case 1: inv = y % 2 == 0; break;
                case 2: inv = x % 3 == 0; break;
                case 3: inv = (x + y) % 3 == 0; break;
                case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                case 5: inv = x * y % 2 + x * y % 3 == 0; break;
                case 6: inv = (x * y % 2 + x * y % 3) % 2 == 0; break;
                default: inv = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
            }
            if (inv) mod[x, y] = !mod[x, y];
        }
    }

    static int Penalty(bool[,] m, int size)
    {
        int score = 0, dark = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < size; a++)
            {
                int run = 1;
                for (int b = 1; b < size; b++)
                {
                    bool cur = pass == 0 ? m[b, a] : m[a, b], prev = pass == 0 ? m[b - 1, a] : m[a, b - 1];
                    if (cur == prev) { run++; if (run == 5) score += 3; else if (run > 5) score++; }
                    else run = 1;
                }
                for (int b = 0; b + 10 < size; b++)
                {
                    bool p1 = true, p2 = true;
                    bool[] pat = { true, false, true, true, true, false, true, false, false, false, false };
                    for (int k = 0; k < 11; k++)
                    {
                        bool v = pass == 0 ? m[b + k, a] : m[a, b + k];
                        if (v != pat[k]) p1 = false;
                        if (v != pat[10 - k]) p2 = false;
                    }
                    if (p1) score += 40; if (p2) score += 40;
                }
            }
        for (int y = 0; y < size - 1; y++) for (int x = 0; x < size - 1; x++)
        {
            bool c = m[x, y];
            if (c == m[x + 1, y] && c == m[x, y + 1] && c == m[x + 1, y + 1]) score += 3;
        }
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (m[x, y]) dark++;
        int total = size * size, k2 = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        return score + Math.Max(0, k2) * 10;
    }

    public static Bitmap Render(bool[,] mod, int scale, Color dark, Color light)
    {
        int size = mod.GetLength(0), quiet = 4, px = (size + quiet * 2) * scale;
        var bmp = new Bitmap(px, px);
        using (var g = Graphics.FromImage(bmp))
        using (var b = new SolidBrush(dark))
        {
            g.Clear(light);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                if (mod[x, y]) g.FillRectangle(b, (x + quiet) * scale, (y + quiet) * scale, scale, scale);
        }
        return bmp;
    }
}
