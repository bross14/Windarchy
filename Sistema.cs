// Acceso directo a Wi-Fi (Native Wifi API) y volumen (Core Audio) sin pasar por los menús de Windows.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

// ---------------- Wi-Fi ----------------
static class Wifi
{
    public class Net
    {
        public string Ssid, Profile; public uint Signal;
        public bool Secured, Connected, HasProfile; public int Auth, Cipher;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WLAN_CONNECTION_PARAMETERS
    {
        public int mode; [MarshalAs(UnmanagedType.LPWStr)] public string profile;
        public IntPtr ssid, bssids; public int bssType; public uint flags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WLAN_AVAILABLE_NETWORK
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string profileName;
        public uint ssidLen; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] ssid;
        public int bssType; public uint numBssids; public int connectable; public uint notConnectableReason;
        public uint numPhyTypes; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public int[] phyTypes;
        public int morePhyTypes; public uint signalQuality; public int securityEnabled;
        public int authAlgorithm; public int cipherAlgorithm; public uint flags; public uint reserved;
    }

    [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint ver, IntPtr res, out uint neg, out IntPtr h);
    [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h, IntPtr res);
    [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h, IntPtr res, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern uint WlanScan(IntPtr h, ref Guid g, IntPtr ssid, IntPtr ie, IntPtr res);
    [DllImport("wlanapi.dll")] static extern uint WlanGetAvailableNetworkList(IntPtr h, ref Guid g, uint flags, IntPtr res, out IntPtr list);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern uint WlanSetProfile(IntPtr h, ref Guid g, uint flags, string xml, string sd, bool overwrite, IntPtr res, out uint reason);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern uint WlanDeleteProfile(IntPtr h, ref Guid g, string name, IntPtr res);
    [DllImport("wlanapi.dll")] static extern uint WlanConnect(IntPtr h, ref Guid g, ref WLAN_CONNECTION_PARAMETERS p, IntPtr res);
    [DllImport("wlanapi.dll")] static extern uint WlanDisconnect(IntPtr h, ref Guid g, IntPtr res);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);

    public const uint Unsupported = 0xFFFF0001, NoAdapter = 0xFFFF0002;

    static bool Open(out IntPtr h, out Guid g)
    {
        g = Guid.Empty; uint neg;
        if (WlanOpenHandle(2, IntPtr.Zero, out neg, out h) != 0) return false;
        IntPtr list;
        if (WlanEnumInterfaces(h, IntPtr.Zero, out list) != 0) { WlanCloseHandle(h, IntPtr.Zero); return false; }
        int n = Marshal.ReadInt32(list);
        if (n > 0) { var b = new byte[16]; Marshal.Copy(IntPtr.Add(list, 8), b, 0, 16); g = new Guid(b); }
        WlanFreeMemory(list);
        if (n == 0) { WlanCloseHandle(h, IntPtr.Zero); return false; }
        return true;
    }

    public static uint List(out List<Net> nets)
    {
        nets = new List<Net>();
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return NoAdapter;
        IntPtr list;
        uint r = WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out list);
        if (r == 0)
        {
            int n = Marshal.ReadInt32(list), size = Marshal.SizeOf(typeof(WLAN_AVAILABLE_NETWORK));
            var map = new Dictionary<string, Net>();
            for (int i = 0; i < n; i++)
            {
                var a = (WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(IntPtr.Add(list, 8 + i * size), typeof(WLAN_AVAILABLE_NETWORK));
                string ssid = Encoding.UTF8.GetString(a.ssid, 0, (int)Math.Min(a.ssidLen, 32u));
                if (ssid.Length == 0) continue;
                bool conn = (a.flags & 1) != 0, prof = (a.flags & 2) != 0;
                Net ex;
                if (!map.TryGetValue(ssid, out ex))
                {
                    map[ssid] = new Net { Ssid = ssid, Profile = a.profileName, Signal = a.signalQuality, Secured = a.securityEnabled != 0, Connected = conn, HasProfile = prof, Auth = a.authAlgorithm, Cipher = a.cipherAlgorithm };
                    continue;
                }
                ex.Signal = Math.Max(ex.Signal, a.signalQuality);
                if (conn) { ex.Connected = true; ex.Profile = a.profileName; }
                if (prof && !ex.HasProfile) { ex.HasProfile = true; ex.Profile = a.profileName; }
            }
            nets = map.Values.OrderByDescending(x => x.Connected).ThenByDescending(x => x.Signal).ToList();
            WlanFreeMemory(list);
        }
        WlanCloseHandle(h, IntPtr.Zero);
        return r;
    }

    public static void Scan()
    {
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return;
        WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        WlanCloseHandle(h, IntPtr.Zero);
    }

    public static string ConnectedSsid()
    {
        List<Net> l;
        if (List(out l) != 0) return null;
        var c = l.FirstOrDefault(x => x.Connected);
        return c == null ? null : c.Ssid;
    }

    public static bool SupportsKey(Net n) { return !n.Secured || n.Auth == 1 || n.Auth == 4 || n.Auth == 7 || n.Auth == 9; }

    static string ProfileXml(Net n, string key)
    {
        string ssid = SecurityElement.Escape(n.Ssid), auth, enc;
        bool open = !n.Secured || n.Auth == 1;
        if (open) { auth = "open"; enc = "none"; }
        else if (n.Auth == 7) auth = "WPA2PSK";
        else if (n.Auth == 4) auth = "WPAPSK";
        else if (n.Auth == 9) auth = "WPA3SAE";
        else return null;
        if (!open) enc = n.Cipher == 2 ? "TKIP" : "AES"; else enc = "none";
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">");
        sb.Append("<name>").Append(ssid).Append("</name><SSIDConfig><SSID><name>").Append(ssid).Append("</name></SSID></SSIDConfig>");
        sb.Append("<connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security><authEncryption>");
        sb.Append("<authentication>").Append(auth).Append("</authentication><encryption>").Append(enc).Append("</encryption><useOneX>false</useOneX></authEncryption>");
        if (!open) sb.Append("<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>").Append(SecurityElement.Escape(key ?? "")).Append("</keyMaterial></sharedKey>");
        sb.Append("</security></MSM></WLANProfile>");
        return sb.ToString();
    }

    // Conecta; si la red no tenía perfil lo crea (createdProfile = true) con la contraseña indicada.
    public static uint Connect(Net n, string key, out bool createdProfile)
    {
        createdProfile = false;
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return NoAdapter;
        try
        {
            string profile = n.Profile;
            if (!n.HasProfile)
            {
                string xml = ProfileXml(n, key);
                if (xml == null) return Unsupported;
                uint reason; uint s = WlanSetProfile(h, ref g, 0, xml, null, true, IntPtr.Zero, out reason);
                if (s != 0) return s;
                profile = n.Ssid; createdProfile = true;
            }
            var p = new WLAN_CONNECTION_PARAMETERS { mode = 0, profile = profile, bssType = 1 };
            return WlanConnect(h, ref g, ref p, IntPtr.Zero);
        }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
    }

    public static void DeleteProfile(string name)
    {
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return;
        WlanDeleteProfile(h, ref g, name, IntPtr.Zero);
        WlanCloseHandle(h, IntPtr.Zero);
    }

    public static void Disconnect()
    {
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return;
        WlanDisconnect(h, ref g, IntPtr.Zero);
        WlanCloseHandle(h, IntPtr.Zero);
    }

    public static string ErrorText(uint r)
    {
        if (r == 5) return "Falta el permiso de ubicación.";
        if (r == Unsupported) return "Esta red usa seguridad de empresa; configúrala en Windows.";
        if (r == NoAdapter) return "No se encontró un adaptador Wi-Fi.";
        return "Error de Wi-Fi (" + r + ").";
    }
}

// ---------------- Volumen ----------------
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumeratorCom { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
    [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
    [PreserveSig] int GetChannelCount(out uint c);
    [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
    [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx);
    [PreserveSig] int GetMasterVolumeLevel(out float db);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
    [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float v, ref Guid ctx);
    [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}

static class Audio
{
    static IAudioEndpointVolume Endpoint()
    {
        IMMDeviceEnumerator en = null; IMMDevice dev = null;
        try
        {
            en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return null;
            return o as IAudioEndpointVolume;
        }
        catch { return null; }
        finally
        {
            if (dev != null) Marshal.ReleaseComObject(dev);
            if (en != null) Marshal.ReleaseComObject(en);
        }
    }

    public static bool Get(out int pct, out bool mute)
    {
        pct = -1; mute = false;
        var ep = Endpoint(); if (ep == null) return false;
        try { float v; ep.GetMasterVolumeLevelScalar(out v); ep.GetMute(out mute); pct = (int)Math.Round(v * 100); return true; }
        catch { return false; }
        finally { Marshal.ReleaseComObject(ep); }
    }

    public static void Set(int pct)
    {
        var ep = Endpoint(); if (ep == null) return;
        try { Guid g = Guid.Empty; ep.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, pct)) / 100f, ref g); }
        catch { }
        finally { Marshal.ReleaseComObject(ep); }
    }

    public static void SetMute(bool m)
    {
        var ep = Endpoint(); if (ep == null) return;
        try { Guid g = Guid.Empty; ep.SetMute(m, ref g); }
        catch { }
        finally { Marshal.ReleaseComObject(ep); }
    }

    public static void Step(int delta)
    {
        int p; bool m;
        if (!Get(out p, out m)) return;
        Set(p + delta);
        if (m && delta > 0) SetMute(false);
    }
}
