// Audio avanzado (salidas de sonido y volumen por aplicación) y contraseña de la red Wi-Fi guardada.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

[StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
[StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public short vt, r1, r2, r3; public IntPtr p, p2; }

[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore
{
    [PreserveSig] int GetCount(out int c);
    [PreserveSig] int GetAt(int i, out PROPERTYKEY k);
    [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceFull
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore ps);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetState(out int st);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out int c);
    [PreserveSig] int Item(int i, out IMMDeviceFull d);
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumeratorFull
{
    [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDeviceFull d);
}

[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig
{
    [PreserveSig] int GetMixFormat(string id, IntPtr f);
    [PreserveSig] int GetDeviceFormat(string id, int d, IntPtr f);
    [PreserveSig] int ResetDeviceFormat(string id);
    [PreserveSig] int SetDeviceFormat(string id, IntPtr a, IntPtr b);
    [PreserveSig] int GetProcessingPeriod(string id, int d, IntPtr a, IntPtr b);
    [PreserveSig] int SetProcessingPeriod(string id, IntPtr a);
    [PreserveSig] int GetShareMode(string id, IntPtr m);
    [PreserveSig] int SetShareMode(string id, IntPtr m);
    [PreserveSig] int GetPropertyValue(string id, IntPtr k, IntPtr v);
    [PreserveSig] int SetPropertyValue(string id, IntPtr k, IntPtr v);
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    [PreserveSig] int SetEndpointVisibility(string id, int v);
}

[ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(IntPtr g, int f, IntPtr c);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr g, int f, IntPtr v);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int c);
    [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s);
}

[ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int st);
    [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n);
    [PreserveSig] int SetDisplayName(string n, IntPtr g);
    [PreserveSig] int GetIconPath(out IntPtr p);
    [PreserveSig] int SetIconPath(string p, IntPtr g);
    [PreserveSig] int GetGroupingParam(out Guid g);
    [PreserveSig] int SetGroupingParam(IntPtr g, IntPtr c);
    [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
    [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
    [PreserveSig] int GetSessionIdentifier(out IntPtr s);
    [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s);
    [PreserveSig] int GetProcessId(out uint pid);
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float v, ref Guid ctx);
    [PreserveSig] int GetMasterVolume(out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}

class AudioOut { public string Id, Name; public bool Default; }
class AppVolume { public uint Pid; public string Name; public int Volume; public bool Mute; }

static class AudioPlus
{
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    static readonly Guid FriendlyFmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");

    static IMMDeviceEnumeratorFull Enum() { return (IMMDeviceEnumeratorFull)new MMDeviceEnumeratorCom(); }

    static string Name(IMMDeviceFull d)
    {
        IPropertyStore ps;
        if (d.OpenPropertyStore(0, out ps) != 0 || ps == null) return "?";
        try
        {
            var k = new PROPERTYKEY { fmtid = FriendlyFmt, pid = 14 }; PROPVARIANT v;
            if (ps.GetValue(ref k, out v) != 0) return "?";
            string s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "?";
            PropVariantClear(ref v);
            return s;
        }
        finally { Marshal.ReleaseComObject(ps); }
    }

    public static List<AudioOut> Outputs()
    {
        var l = new List<AudioOut>();
        try
        {
            var en = Enum();
            string defId = null; IMMDeviceFull def;
            if (en.GetDefaultAudioEndpoint(0, 1, out def) == 0 && def != null) { def.GetId(out defId); Marshal.ReleaseComObject(def); }
            IMMDeviceCollection col;
            if (en.EnumAudioEndpoints(0, 1, out col) == 0)
            {
                int n; col.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IMMDeviceFull d; if (col.Item(i, out d) != 0) continue;
                    string id; d.GetId(out id);
                    l.Add(new AudioOut { Id = id, Name = Name(d), Default = id == defId });
                    Marshal.ReleaseComObject(d);
                }
                Marshal.ReleaseComObject(col);
            }
            Marshal.ReleaseComObject(en);
        }
        catch (Exception e) { Log.Error("salidas de audio", e); }
        return l;
    }

    public static void SetDefault(string id)
    {
        try
        {
            var pc = (IPolicyConfig)new PolicyConfigClient();
            for (int role = 0; role < 3; role++) pc.SetDefaultEndpoint(id, role);
            Marshal.ReleaseComObject(pc);
        }
        catch (Exception e) { Log.Error("cambiar salida", e); }
    }

    static List<ISimpleAudioVolume> sessionsCache = new List<ISimpleAudioVolume>();

    public static List<AppVolume> Apps()
    {
        var l = new List<AppVolume>();
        try
        {
            var en = Enum(); IMMDeviceFull d;
            if (en.GetDefaultAudioEndpoint(0, 1, out d) != 0) return l;
            Guid iid = typeof(IAudioSessionManager2).GUID; object o;
            d.Activate(ref iid, 23, IntPtr.Zero, out o);
            var mgr = (IAudioSessionManager2)o; IAudioSessionEnumerator se; mgr.GetSessionEnumerator(out se);
            int n; se.GetCount(out n);
            var seen = new HashSet<uint>();
            for (int i = 0; i < n; i++)
            {
                IAudioSessionControl2 s; if (se.GetSession(i, out s) != 0) continue;
                uint pid; s.GetProcessId(out pid); int st; s.GetState(out st);
                var vol = s as ISimpleAudioVolume;
                if (pid == 0 || st == 2 || vol == null || !seen.Add(pid)) continue;
                float v; bool m; vol.GetMasterVolume(out v); vol.GetMute(out m);
                string name = null;
                try
                {
                    var p = Process.GetProcessById((int)pid);
                    name = p.ProcessName;
                    try { var desc = p.MainModule.FileVersionInfo.FileDescription; if (!string.IsNullOrEmpty(desc)) name = desc; } catch { }
                }
                catch { }
                if (string.IsNullOrEmpty(name)) continue;          // proceso del sistema sin nombre accesible
                if (name.Length > 0) name = char.ToUpper(name[0]) + name.Substring(1);
                l.Add(new AppVolume { Pid = pid, Name = name, Volume = (int)Math.Round(v * 100), Mute = m });
            }
        }
        catch (Exception e) { Log.Error("volumen por app", e); }
        return l.OrderBy(a => a.Name).ToList();
    }

    public static void SetApp(uint pid, int vol, bool? mute)
    {
        try
        {
            var en = Enum(); IMMDeviceFull d;
            if (en.GetDefaultAudioEndpoint(0, 1, out d) != 0) return;
            Guid iid = typeof(IAudioSessionManager2).GUID; object o;
            d.Activate(ref iid, 23, IntPtr.Zero, out o);
            IAudioSessionEnumerator se; ((IAudioSessionManager2)o).GetSessionEnumerator(out se);
            int n; se.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IAudioSessionControl2 s; if (se.GetSession(i, out s) != 0) continue;
                uint p; s.GetProcessId(out p);
                if (p != pid) continue;
                var v = s as ISimpleAudioVolume; if (v == null) continue;
                Guid g = Guid.Empty;
                if (vol >= 0) v.SetMasterVolume(Math.Max(0, Math.Min(100, vol)) / 100f, ref g);
                if (mute.HasValue) v.SetMute(mute.Value, ref g);
            }
        }
        catch (Exception e) { Log.Error("volumen de app", e); }
    }
}

// ---------------- Contraseña y olvido de redes Wi-Fi ----------------
static class WifiExtra
{
    [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint ver, IntPtr res, out uint neg, out IntPtr h);
    [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h, IntPtr res);
    [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h, IntPtr res, out IntPtr list);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern uint WlanGetProfile(IntPtr h, ref Guid g, string name, IntPtr res, out IntPtr xml, ref uint flags, out uint access);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern uint WlanDeleteProfile(IntPtr h, ref Guid g, string name, IntPtr res);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);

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

    // Devuelve la contraseña guardada o null si Windows no la entrega (redes de todos los usuarios necesitan administrador).
    public static string Password(string profile)
    {
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return null;
        try
        {
            IntPtr xml; uint flags = 4 | 8, access;      // PLAINTEXT_KEY | GET_USER_PROFILE
            if (WlanGetProfile(h, ref g, profile, IntPtr.Zero, out xml, ref flags, out access) != 0) return null;
            string s = Marshal.PtrToStringUni(xml); WlanFreeMemory(xml);
            if (Regex.IsMatch(s, @"<protected>\s*true", RegexOptions.IgnoreCase)) return null;
            var m = Regex.Match(s, @"<keyMaterial>(.*?)</keyMaterial>", RegexOptions.Singleline);
            if (!m.Success) return s.Contains("<authentication>open</authentication>") ? "" : null;
            return System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);
        }
        catch { return null; }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
    }

    public static bool Forget(string profile)
    {
        IntPtr h; Guid g;
        if (!Open(out h, out g)) return false;
        try { return WlanDeleteProfile(h, ref g, profile, IntPtr.Zero) == 0; }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
    }

    public static string QrText(string ssid, string pwd, bool secured)
    {
        Func<string, string> esc = x => Regex.Replace(x ?? "", @"([\\;,:""])", @"\$1");
        return "WIFI:T:" + (secured ? "WPA" : "nopass") + ";S:" + esc(ssid) + ";" + (secured ? "P:" + esc(pwd) + ";" : "") + ";";
    }
}
