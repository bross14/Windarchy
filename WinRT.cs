// APIs modernas de Windows (música en reproducción, radios Wi-Fi/Bluetooth, dispositivos Bluetooth, pantalla de bloqueo).
// Se llaman siempre desde hilos en segundo plano y se espera su resultado sondeando su estado.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Windows.Devices.Radios;
using Windows.Media.Control;

static class RT
{
    public static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op, int ms = 6000)
    {
        var info = (Windows.Foundation.IAsyncInfo)op;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (info.Status == Windows.Foundation.AsyncStatus.Started && sw.ElapsedMilliseconds < ms) Thread.Sleep(10);
        if (info.Status != Windows.Foundation.AsyncStatus.Completed) throw new TimeoutException();
        return op.GetResults();
    }

    public static void Wait(Windows.Foundation.IAsyncAction op, int ms = 6000)
    {
        var info = (Windows.Foundation.IAsyncInfo)op;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (info.Status == Windows.Foundation.AsyncStatus.Started && sw.ElapsedMilliseconds < ms) Thread.Sleep(10);
    }
}

// ---------------- Música en reproducción ----------------
static class NowPlaying
{
    public static volatile string Title = "", Artist = "", App = "";
    public static volatile bool Playing, Available;
    static GlobalSystemMediaTransportControlsSessionManager mgr;
    static int busy;

    // Se llama periódicamente; actualiza los campos en segundo plano.
    public static void Poll()
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                if (mgr == null) mgr = RT.Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var s = mgr.GetCurrentSession();
                if (s == null) { Available = false; Title = Artist = App = ""; Playing = false; }
                else
                {
                    var p = RT.Wait(s.TryGetMediaPropertiesAsync());
                    Title = p.Title ?? ""; Artist = p.Artist ?? ""; App = s.SourceAppUserModelId ?? "";
                    Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    Available = Title.Length > 0;
                }
            }
            catch { Available = false; }
            finally { Interlocked.Exchange(ref busy, 0); }
        });
    }
}

// ---------------- Radios (Wi-Fi y Bluetooth) ----------------
static class Radios
{
    public static volatile int Wifi = -1, Bluetooth = -1;     // -1 desconocido, 0 apagado, 1 encendido
    static int busy;

    public static void Poll(Action done)
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                RT.Wait(Radio.RequestAccessAsync());
                int w = -1, b = -1;
                foreach (var r in RT.Wait(Radio.GetRadiosAsync()))
                {
                    int st = r.State == RadioState.On ? 1 : 0;
                    if (r.Kind == RadioKind.WiFi) w = Math.Max(w, st);
                    else if (r.Kind == RadioKind.Bluetooth) b = Math.Max(b, st);
                }
                Wifi = w; Bluetooth = b;
            }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); if (done != null) done(); }
        });
    }

    public static void Set(RadioKind kind, bool on, Action done)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                foreach (var r in RT.Wait(Radio.GetRadiosAsync()))
                    if (r.Kind == kind) RT.Wait(r.SetStateAsync(on ? RadioState.On : RadioState.Off));
            }
            catch (Exception e) { Log.Error("radio", e); }
            Poll(done);
        });
    }
}

// ---------------- Dispositivos Bluetooth emparejados ----------------
class BtDevice { public string Name, Id; public bool Connected; }

static class BtDevices
{
    public static volatile List<BtDevice> List = new List<BtDevice>();
    static int busy;

    public static void Poll(Action done)
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            var l = new List<BtDevice>();
            try
            {
                string sel = Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromPairingState(true);
                foreach (var d in RT.Wait(Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(sel)))
                {
                    var dev = new BtDevice { Name = d.Name, Id = d.Id };
                    try
                    {
                        var bd = RT.Wait(Windows.Devices.Bluetooth.BluetoothDevice.FromIdAsync(d.Id), 3000);
                        if (bd != null) { dev.Connected = bd.ConnectionStatus == Windows.Devices.Bluetooth.BluetoothConnectionStatus.Connected; bd.Dispose(); }
                    }
                    catch { }
                    l.Add(dev);
                }
            }
            catch (Exception e) { Log.Error("bluetooth", e); }
            List = l.OrderByDescending(x => x.Connected).ThenBy(x => x.Name).ToList();
            Interlocked.Exchange(ref busy, 0);
            if (done != null) done();
        });
    }
}

// ---------------- Imagen de la pantalla de bloqueo ----------------
static class LockScreenImage
{
    public static void Set(string path)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var file = RT.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(path));
                RT.Wait(Windows.System.UserProfile.LockScreen.SetImageFileAsync(file));
                Log.Write("Fondo de bloqueo aplicado");
            }
            catch (Exception e) { Log.Error("fondo de bloqueo", e); }
        });
    }
}
