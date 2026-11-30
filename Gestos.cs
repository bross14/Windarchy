// Gestos del panel táctil (como en Hyprland): deslizar con 3 dedos cambia de escritorio, abre la vista general…
// Mosaico lee el panel táctil de precisión con Raw Input (página HID 0x0D, uso 0x05) aunque no tenga el foco
// (RIDEV_INPUTSINK) y reconoce el gesto él mismo. Los gestos de 3 dedos de Windows deben estar en "Nada"
// (Configuración → Panel táctil) para que no actúen los dos a la vez.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Gestos
{
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint header);
    [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pre, byte[] caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort len, IntPtr pre);
    [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pre, byte[] report, uint len);
    [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, ushort[] list, ref uint n, IntPtr pre, byte[] report, uint len);
    const int HIDP_OK = 0x00110000;

    class Dispositivo { public IntPtr Pre; public List<ushort> Contactos = new List<ushort>(); public int MaxX = 1, MaxY = 1; }
    static readonly Dictionary<IntPtr, Dispositivo> disp = new Dictionary<IntPtr, Dispositivo>();
    static Receptor receptor;

    // Estado del gesto en curso
    static int esperados, recibidos, dedos; static double sx, sy;              // fotograma (puede venir en varios informes)
    static bool activo, disparado; static double x0, y0;                         // inicio del gesto de 3 dedos

    class Receptor : NativeWindow
    {
        public Receptor() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00FF) { try { Entrada(m.LParam); } catch { } }   // WM_INPUT
            base.WndProc(ref m);
        }
    }

    public static void Start()
    {
        if (receptor != null) return;
        try
        {
            receptor = new Receptor();
            var d = new[] { new RAWINPUTDEVICE { UsagePage = 0x0D, Usage = 0x05, Flags = 0x100, Target = receptor.Handle } };   // RIDEV_INPUTSINK
            if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
                Log.Write("Gestos: no se pudo registrar el panel táctil (" + Marshal.GetLastWin32Error() + ")");
        }
        catch (Exception e) { Log.Error("gestos: iniciar", e); }
    }

    // ---- decisión pura (se prueba en --pruebas) ----
    // dx, dy: desplazamiento del centro de los 3 dedos, en fracción del ancho/alto del panel (0..1).
    public const double Umbral = 0.18;
    public static string Clasificar(double dx, double dy)
    {
        double ax = Math.Abs(dx), ay = Math.Abs(dy);
        if (ax >= Umbral && ax > ay * 1.4) return dx < 0 ? "izquierda" : "derecha";
        if (ay >= Umbral && ay > ax * 1.4) return dy < 0 ? "arriba" : "abajo";
        return null;
    }

    public static string AccionPara(string dir)
    {
        string a = dir == "izquierda" ? Config.GestureLeft : dir == "derecha" ? Config.GestureRight : dir == "arriba" ? Config.GestureUp : dir == "abajo" ? Config.GestureDown : "";
        return Actions.IndexOf(a) >= 0 ? a : null;
    }

    // ---- lectura del informe HID ----
    static Dispositivo Info(IntPtr h)
    {
        Dispositivo d;
        if (disp.TryGetValue(h, out d)) return d;
        d = new Dispositivo();
        uint size = 0; GetRawInputDeviceInfo(h, 0x20000005, IntPtr.Zero, ref size);   // RIDI_PREPARSEDDATA
        if (size == 0) { disp[h] = d; return d; }
        d.Pre = Marshal.AllocHGlobal((int)size);
        GetRawInputDeviceInfo(h, 0x20000005, d.Pre, ref size);
        var caps = new byte[64];
        if (HidP_GetCaps(d.Pre, caps) == HIDP_OK)
        {
            ushort n = BitConverter.ToUInt16(caps, 48);   // NumberInputValueCaps
            var vc = new byte[n * 72];
            if (HidP_GetValueCaps(0, vc, ref n, d.Pre) == HIDP_OK)
                for (int i = 0; i < n; i++)
                {
                    int o = i * 72;
                    ushort page = BitConverter.ToUInt16(vc, o), link = BitConverter.ToUInt16(vc, o + 6), usage = BitConverter.ToUInt16(vc, o + 56);
                    int max = BitConverter.ToInt32(vc, o + 44);
                    if (page == 0x01 && usage == 0x30) { if (!d.Contactos.Contains(link)) d.Contactos.Add(link); d.MaxX = Math.Max(1, max); }
                    if (page == 0x01 && usage == 0x31) d.MaxY = Math.Max(1, max);
                }
        }
        disp[h] = d;
        Log.Write("Gestos: panel táctil con " + d.Contactos.Count + " contactos por informe");
        return d;
    }

    static void Entrada(IntPtr lParam)
    {
        uint hdr = (uint)(IntPtr.Size == 8 ? 24 : 16), size = 0;
        GetRawInputData(lParam, 0x10000003, IntPtr.Zero, ref size, hdr);   // RID_INPUT
        if (size == 0) return;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, 0x10000003, buf, ref size, hdr) != size) return;
            if (Marshal.ReadInt32(buf, 0) != 2) return;   // RIM_TYPEHID
            var dev = Info(Marshal.ReadIntPtr(buf, 8));
            if (dev.Pre == IntPtr.Zero || dev.Contactos.Count == 0) return;
            int sizeHid = Marshal.ReadInt32(buf, (int)hdr), count = Marshal.ReadInt32(buf, (int)hdr + 4);
            for (int r = 0; r < count; r++)
            {
                var rep = new byte[sizeHid];
                Marshal.Copy(new IntPtr(buf.ToInt64() + hdr + 8 + r * sizeHid), rep, 0, sizeHid);
                Informe(dev, rep);
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    static void Informe(Dispositivo d, byte[] rep)
    {
        uint cc;
        // El número de contactos solo viene en el primer informe de cada fotograma.
        if (HidP_GetUsageValue(0, 0x0D, 0, 0x54, out cc, d.Pre, rep, (uint)rep.Length) == HIDP_OK && cc > 0)
        { esperados = (int)cc; recibidos = 0; dedos = 0; sx = sy = 0; }
        var lista = new ushort[16];
        foreach (var link in d.Contactos)
        {
            if (recibidos >= esperados) break;
            uint n = (uint)lista.Length; bool toca = false;
            if (HidP_GetUsages(0, 0x0D, link, lista, ref n, d.Pre, rep, (uint)rep.Length) == HIDP_OK)
                for (int i = 0; i < n; i++) if (lista[i] == 0x42) toca = true;   // Tip Switch
            uint x, y;
            if (HidP_GetUsageValue(0, 0x01, link, 0x30, out x, d.Pre, rep, (uint)rep.Length) != HIDP_OK) continue;
            HidP_GetUsageValue(0, 0x01, link, 0x31, out y, d.Pre, rep, (uint)rep.Length);
            recibidos++;
            if (toca) { dedos++; sx += x / (double)d.MaxX; sy += y / (double)d.MaxY; }
        }
        if (esperados > 0 && recibidos >= esperados) { Fotograma(dedos, dedos > 0 ? sx / dedos : 0, dedos > 0 ? sy / dedos : 0); esperados = 0; }
    }

    static void Fotograma(int n, double cx, double cy)
    {
        if (n == 3)
        {
            if (!activo) { activo = true; disparado = false; x0 = cx; y0 = cy; return; }
            if (disparado || !Config.Gestures) return;
            var dir = Clasificar(cx - x0, cy - y0);
            if (dir == null) return;
            disparado = true;   // un gesto por deslizamiento: hasta levantar los dedos
            var a = AccionPara(dir);
            if (a != null) { Log.Write("Gesto 3 dedos " + dir + " → " + a); Shell.RunAction(a); }
        }
        else activo = false;   // al levantar dedos (o con 4), el gesto termina
    }
}
