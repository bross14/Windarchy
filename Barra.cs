// Shell (coordina todo el entorno) y la barra con módulos configurables (una por monitor).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Shell
{
    public static float S = 1;
    public static readonly Workspaces Ws = new Workspaces();
    public static List<Bar> Bars = new List<Bar>();
    public static Bar Primary;
    static WifiFlyout wifiFly; static VolumeFlyout volFly; static CalendarFlyout calFly; static BatteryFlyout batFly;
    static BluetoothFlyout btFly; static QuickPanel quick; static SettingsFlyout settings;
    public static Launcher Launch;
    static Osd osd; static CheatSheet cheat; static Overview overview; public static ThumbPopup Thumb;
    static FadeOverlay fade; static FrameRing ring; static Dimmer dimmer;
    static readonly Timer timer = new Timer { Interval = 1000 }, quickTimer = new Timer { Interval = 30 }, decorTimer = new Timer { Interval = 16 }, autoHide = new Timer { Interval = 120 }, reload = new Timer { Interval = 400 };
    static Native.WinEventProc evFg, evWin, evLoc, evMove, evMenu; static IntPtr hFg, hWin, hMin, hLoc, hMove, hCloak, hMenu;
    static readonly Timer menuTimer = new Timer { Interval = 200 };

    static void OnMenuPopup(IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm)
    {
        if (ev == 0x0006) { menuTimer.Stop(); BarsTopmost(false); }   // EVENT_SYSTEM_MENUPOPUPSTART
        else { menuTimer.Stop(); menuTimer.Start(); }                 // END: se espera un poco por si se abre un submenú
    }

    static void BarsTopmost(bool top)
    {
        foreach (var b in Bars)
            try { Native.SetWindowPos(b.Handle, top ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); } catch { }
    }
    static FileSystemWatcher watcher;
    static int origTaskbar = -1; static bool taskbarHidden;
    static string lastSig = ""; static IntPtr lastActive; static int ticks, lastBatAlert = 101;
    public static string Title = "";
    public static int Cpu, VolPct = -1, DiskPct = -1; public static bool VolMute; public static double RamG;
    public static string Net = "…", NetSpeed = "", Kbd = "";
    public static readonly List<int> CpuHist = new List<int>(), RamHist = new List<int>();
    static long pIdle, pKernel, pUser, netRx = -1, netTx = -1;
    static bool cleaned;
    static string lastDarkTheme = "Mosaico";

    public static void Start()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
        BuildBars();
        Launch = new Launcher();
        wifiFly = new WifiFlyout(); volFly = new VolumeFlyout(); calFly = new CalendarFlyout(); batFly = new BatteryFlyout();
        btFly = new BluetoothFlyout(); quick = new QuickPanel(); settings = new SettingsFlyout();
        osd = new Osd(); cheat = new CheatSheet(); overview = new Overview(); Thumb = new ThumbPopup();
        fade = new FadeOverlay(); ring = new FrameRing(); dimmer = new Dimmer();

        KeyHook.Invoker = Primary; KeyHook.OnAction = RunAction; KeyHook.VolumeKeys = Config.VolumeOsd;
        KeyHook.Start();
        ClipWatcher.Start();
        Brightness.Changed = v => { try { Primary.BeginInvoke(new Action(delegate { Osd(L.T("Brillo", "Brightness"), v); })); } catch { } };
        Brightness.Watch();
        Notifs.Start();
        Gestos.Start();

        Ws.NewWindow = delegate (IntPtr h)
        {
            if (Config.Corners != 0) Native.Corners(h, Config.Corners == 1 ? 1 : Config.Corners == 3 ? 3 : 2);
            bool act = h == Native.GetForegroundWindow();
            Native.Border(h, Native.ColorRef(act ? Theme.Accent : Theme.Inactive));
            if (act) lastActive = h;
        };
        Ws.LoadState();
        Tiler.Done = delegate { decorTimer.Start(); };

        evFg = OnForeground; hFg = Native.SetWinEventHook(3, 3, IntPtr.Zero, evFg, 0, 0, 2);
        evWin = delegate (IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm) { if (obj == 0 && child == 0 && hwnd != IntPtr.Zero && !quickTimer.Enabled) quickTimer.Start(); };
        hWin = Native.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, evWin, 0, 0, 2);
        hMin = Native.SetWinEventHook(0x16, 0x17, IntPtr.Zero, evWin, 0, 0, 2);
        // Las apps UWP aparecen y desaparecen "descubriéndose" (cloak/uncloak), no mostrándose: sin esto tardaban hasta el siguiente tick.
        hCloak = Native.SetWinEventHook(0x8017, 0x8018, IntPtr.Zero, evWin, 0, 0, 2);
        evLoc = delegate (IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm)
        {
            if (obj != 0 || hwnd == IntPtr.Zero) return;
            if (hwnd == Native.GetForegroundWindow()) { CheckFullscreen(); if (!Tiler.Animating) decorTimer.Start(); }
        };
        hLoc = Native.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, evLoc, 0, 0, 2);
        evMove = OnMoveSize; hMove = Native.SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, evMove, 0, 0, 2);
        // Menús de las apps (p. ej. el de un icono de la bandeja): Windows los sube hasta el borde de la pantalla y la
        // barra, que está siempre delante, les tapaba la parte de arriba. Mientras hay un menú, la barra va detrás.
        evMenu = OnMenuPopup; hMenu = Native.SetWinEventHook(0x0006, 0x0007, IntPtr.Zero, evMenu, 0, 0, 2);
        menuTimer.Tick += delegate { menuTimer.Stop(); BarsTopmost(true); };

        quickTimer.Tick += delegate { quickTimer.Stop(); Retile(); Invalidate(); };
        decorTimer.Tick += delegate { decorTimer.Stop(); UpdateDecor(); };
        timer.Tick += delegate { Tick(); };
        autoHide.Tick += delegate { foreach (var b in Bars) b.AutoHideStep(); };
        reload.Tick += delegate { reload.Stop(); LiveReload(); };

        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { try { Primary.BeginInvoke(new Action(OnDisplayChanged)); } catch { } };
        // Apagar, reiniciar o cerrar sesión: antes de que Windows pida a las apps que se cierren, todo vuelve a estar
        // visible. Así un "¿guardar cambios?" no se queda oculto bloqueando el apagado (o perdiendo trabajo).
        // Es síncrono (Invoke): Windows espera a que termine.
        Microsoft.Win32.SystemEvents.SessionEnding += delegate (object s, Microsoft.Win32.SessionEndingEventArgs e)
        {
            try { Primary.Invoke(new Action(delegate { OnWindowsSessionEnding(e.Reason.ToString()); })); } catch { }
        };
        // Al volver de suspender o hibernar, explorer a veces vuelve a mostrar la barra de tareas.
        Microsoft.Win32.SystemEvents.PowerModeChanged += delegate (object s, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode != Microsoft.Win32.PowerModes.Resume) return;
            try { Primary.BeginInvoke(new Action(OnResume)); } catch { }
        };
        try
        {
            watcher = new FileSystemWatcher(Config.Dir) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName, EnableRaisingEvents = true };
            FileSystemEventHandler h = delegate (object s, FileSystemEventArgs e)
            {
                string n = e.Name.ToLowerInvariant();
                if (n == "ajustes.ini" || n == "atajos.ini") try { Primary.BeginInvoke(new Action(delegate { reload.Stop(); reload.Start(); })); } catch { }
            };
            watcher.Changed += h; watcher.Created += h;
        }
        catch (Exception e) { Log.Error("vigilar ajustes", e); }

        if (Config.HideTaskbar) SetTaskbarAutoHide(true);
        if (Wallpaper.IsOurs()) { if (!File.Exists(Wallpaper.PathFor(Ws.Current))) Wallpaper.GenerateAll(); Wallpaper.Apply(Ws.Current); }
        GetCpu();
        Radios.Poll(null); NowPlaying.Poll();
        if (Config.BarAutoHide) autoHide.Start();
        Tick(); timer.Start();
        Log.Write("Shell iniciado: " + Bars.Count + " barra(s), escala " + S);
    }

    // ---------- barras ----------
    static void BuildBars()
    {
        foreach (var b in Bars) { b.Unregister(); b.Close(); b.Dispose(); }
        Bars = new List<Bar>();
        foreach (var scr in Screen.AllScreens.OrderByDescending(s => s.Primary))
        {
            var b = new Bar(scr);
            Bars.Add(b);
            b.Show();
            b.Register();
        }
        Primary = Bars[0];
        if (KeyHook.Invoker != null) KeyHook.Invoker = Primary;
    }

    public static Rectangle BarRect(Screen scr)
    {
        var b = Bars.FirstOrDefault(x => x.Scr.DeviceName == scr.DeviceName) ?? Primary;
        return b.BarBounds;
    }

    static void OnDisplayChanged()
    {
        try
        {
            Log.Write("Cambio de pantalla");
            var names = Screen.AllScreens.Select(s => s.DeviceName + s.Bounds).OrderBy(x => x).ToList();
            var have = Bars.Select(b => b.Scr.DeviceName + b.Scr.Bounds).OrderBy(x => x).ToList();
            if (!names.SequenceEqual(have)) BuildBars();
            else foreach (var b in Bars) b.Reposition();
            if (Wallpaper.IsOurs()) { Wallpaper.GenerateAll(); Wallpaper.Apply(Ws.Current); }
            lastSig = ""; Retile(); Invalidate();
        }
        catch (Exception e) { Log.Error("cambio de pantalla", e); }
    }

    public static void Invalidate() { foreach (var b in Bars) b.Invalidate(); }

    // ---------- acciones ----------
    public static void RunAction(string a)
    {
        try
        {
            IntPtr fg = Native.GetForegroundWindow();
            int n;
            if (a.StartsWith("escritorio_") && int.TryParse(a.Substring(11), out n)) { SwitchTo(n); return; }
            if (a.StartsWith("mover_a_") && int.TryParse(a.Substring(8), out n))
            {
                if (n <= Config.Workspaces) { Ws.Refresh(); Ws.MoveTo(fg, n); Retile(); Osd(L.T("Movida al escritorio ", "Moved to desktop ") + Config.WsName(n), -1); }
                return;
            }
            switch (a)
            {
                case "lanzador": Launch.Toggle(); break;
                case "terminal": Commands.Run(Launcher.TerminalPath(), false); break;
                case "terminal_admin": Commands.Run(Launcher.TerminalPath(), true); break;
                case "cerrar": if (Ws.IsManaged(fg)) Native.PostMessage(fg, 0x10, IntPtr.Zero, IntPtr.Zero); break;
                case "flotante": Ws.ToggleFloat(fg); lastSig = ""; Retile(); Osd(Ws.IsFloating(fg) ? L.T("Flotante", "Floating") : L.T("En mosaico", "Tiled"), -1); break;
                case "pantalla_completa": Ws.ToggleFullscreen(fg); lastSig = ""; Retile(); break;
                case "fijar": Ws.TogglePin(fg); lastSig = ""; Retile(); Osd(Ws.IsPinned(fg) ? L.T("Fijada encima y en todos los escritorios", "Pinned on top, all desktops") : L.T("Desfijada", "Unpinned"), -1); break;
                case "mosaico": lastSig = ""; Retile(); break;
                case "principal": Ws.MakeMaster(fg); lastSig = ""; Retile(); break;
                case "foco_izquierda": case "foco_abajo": case "foco_arriba": case "foco_derecha":
                    { var t = Neighbor(fg, Dir(a)); if (t != IntPtr.Zero) Native.SetForegroundWindow(t); break; }
                case "mover_izquierda": case "mover_abajo": case "mover_arriba": case "mover_derecha":
                    { var t = Neighbor(fg, Dir(a)); if (t != IntPtr.Zero) { Ws.Swap(fg, t); lastSig = ""; Retile(); } break; }
                case "ensanchar": case "estrechar":
                    Config.Ratio = Math.Max(0.25, Math.Min(0.8, Math.Round(Config.Ratio + (a == "ensanchar" ? 0.05 : -0.05), 2)));
                    Config.Save(); lastSig = ""; Retile(); break;
                case "diseno_siguiente": CycleLayout(1); break;
                case "escritorio_siguiente": SwitchTo(Ws.Current % Config.Workspaces + 1); break;
                case "escritorio_anterior": SwitchTo((Ws.Current + Config.Workspaces - 2) % Config.Workspaces + 1); break;
                case "cajon": if (!Ws.ToggleScratch()) Osd(L.T("El cajón está vacío (Super+Alt+S envía una ventana)", "The scratchpad is empty (Super+Alt+S sends a window)"), -1); break;
                case "al_cajon": if (Ws.IsManaged(fg)) { Ws.ToScratch(fg); Retile(); Osd(L.T("Enviada al cajón (Super+S la muestra)", "Sent to scratchpad (Super+S shows it)"), -1); } break;
                case "vista_general": overview.Open(); break;
                case "atajos": cheat.ShowSheet(); break;
                case "menu_wifi": ToggleFly(wifiFly, "red"); break;
                case "menu_volumen": ToggleFly(volFly, "volumen"); break;
                case "menu_bateria": ToggleFly(batFly, "bateria"); break;
                case "menu_calendario": ToggleFly(calFly, "reloj"); break;
                case "menu_bluetooth": ToggleFly(btFly, "bluetooth"); break;
                case "panel_rapido": ToggleFly(quick, "panel"); break;
                case "ajustes": ToggleFly(settings, "reloj"); break;
                case "captura": UI.Open("ms-screenclip:"); break;
                case "bloquear": Native.LockWorkStation(); break;
                case "recargar": Config.Load(); KeyBinds.Load(); ApplyConfig(true); Osd(L.T("Ajustes recargados", "Settings reloaded"), -1); break;
                case "ventanas": Launch.OpenWith(","); break;
                case "portapapeles": Launch.OpenWith("@"); break;
                case "emoji": Launch.OpenWith(":"); break;
                case "archivos": Launch.OpenWith("/"); break;
                case "vol_mas": case "vol_menos":
                    Audio.Step(a == "vol_mas" ? 2 : -2); Audio.Get(out VolPct, out VolMute); Osd(L.T("Volumen", "Volume"), VolMute ? 0 : VolPct); Invalidate(); break;
                case "vol_mute":
                    Audio.Get(out VolPct, out VolMute); Audio.SetMute(!VolMute); VolMute = !VolMute; Osd(VolMute ? L.T("Silenciado", "Muted") : L.T("Volumen", "Volume"), VolMute ? -1 : VolPct); Invalidate(); break;
                case "tema_siguiente":
                    {
                        int i = Array.FindIndex(Theme.All, t => t.Name == Config.ThemeName);
                        Config.ThemeName = Theme.All[(i + 1) % Theme.All.Length].Name; Config.Accent = ""; Config.Save(); ApplyConfig(true); Osd(L.T("Tema: ", "Theme: ") + Config.ThemeName, -1);
                        break;
                    }
                case "cerrar_paneles":
                    foreach (var f in new Form[] { wifiFly, volFly, calFly, batFly, btFly, quick, settings, Launch, cheat }) if (f.Visible) f.Hide();
                    if (overview.Visible) overview.Close2();
                    Thumb.HidePopup();
                    break;
                case "sesion": Sesion.Alternar(); break;
                case "sesion_panico": Sesion.Panico(); break;
                case "salir": Quit(); break;
            }
        }
        catch (Exception e) { Log.Error("acción " + a, e); }
    }

    static int Dir(string a) { return a.EndsWith("izquierda") ? 0 : a.EndsWith("abajo") ? 1 : a.EndsWith("arriba") ? 2 : 3; }

    static void ToggleFly(Flyout f, string module)
    {
        var r = Primary.ModuleRect(module);
        if (r.IsEmpty) r = Primary.RectangleToScreen(new Rectangle(Primary.Width / 2 - 1, 0, 2, Primary.Height));
        f.Toggle(r);
    }

    public static void OpenFly(string module, Rectangle anchor)
    {
        switch (module)
        {
            case "red": wifiFly.Toggle(anchor); break;
            case "volumen": case "musica": volFly.Toggle(anchor); break;
            case "bateria": batFly.Toggle(anchor); break;
            case "reloj": calFly.Toggle(anchor); break;
            case "bluetooth": btFly.Toggle(anchor); break;
            case "panel": quick.Toggle(anchor); break;
        }
    }

    public static bool AnyFlyoutVisible()
    {
        return wifiFly.Visible || volFly.Visible || calFly.Visible || batFly.Visible || btFly.Visible || quick.Visible || settings.Visible || Launch.Visible;
    }

    static IntPtr Neighbor(IntPtr from, int dir)
    {
        var list = Ws.TileList();
        if (list.Count == 0) return IntPtr.Zero;
        if (!list.Contains(from)) return list[0];
        var fr = Native.Frame(from);
        float fx = fr.X + fr.Width / 2f, fy = fr.Y + fr.Height / 2f;
        IntPtr best = IntPtr.Zero; double bestScore = double.MaxValue;
        foreach (var h in list)
        {
            if (h == from) continue;
            var r = Native.Frame(h);
            float dx = r.X + r.Width / 2f - fx, dy = r.Y + r.Height / 2f - fy;
            float main = dir == 0 ? -dx : dir == 3 ? dx : dir == 1 ? dy : -dy, side = dir == 0 || dir == 3 ? Math.Abs(dy) : Math.Abs(dx);
            if (main <= 1) continue;
            double sc = main + side * 2;
            if (sc < bestScore) { bestScore = sc; best = h; }
        }
        return best;
    }

    public static void CycleLayout(int d)
    {
        Config.SetLayout(Ws.Current, Config.LayoutFor(Ws.Current) + d); Config.Save();
        lastSig = ""; Retile(); Invalidate();
        Osd(L.T("Diseño: ", "Layout: ") + Config.LayoutName(Config.LayoutFor(Ws.Current)), -1);
    }

    public static void SwitchTo(int n)
    {
        int old = Ws.Current;
        if (n == old || n < 1 || n > Config.Workspaces) return;
        Ws.Switch(n);
        fade.Play(Config.Transition, n > old);
        if (Config.WallpaperPerWs && Wallpaper.IsOurs()) Wallpaper.Apply(n);
        lastSig = ""; Retile();
        foreach (var b in Bars) b.AnimateWorkspace(n);
        if (Config.Osd) Osd(L.T("Escritorio ", "Desktop ") + n + (Config.WsName(n) != n.ToString() ? " · " + Config.WsName(n) : ""), -1);
    }

    public static void OnWindowsSessionEnding(string motivo)
    {
        try
        {
            bool habia = Sesion.Activa || DiarioSesion.Existe || File.Exists(DiarioSesion.FileDentro);
            Log.Write("Windows termina la sesión (" + motivo + ")" + (habia ? ": se muestran todas las ventanas antes" : ""));
            if (habia) Sesion.Emergencia();
            Ws.RestoreAll();   // también las de otros escritorios de Mosaico
        }
        catch (Exception e) { Log.Error("fin de sesión de Windows", e); }
    }

    static Timer resumeTimer;
    static void OnResume()
    {
        Log.Write("Reanudación tras suspender o hibernar");
        if (resumeTimer == null)
        {
            resumeTimer = new Timer { Interval = 2500 };
            resumeTimer.Tick += delegate { resumeTimer.Stop(); if (Sesion.Activa) OnTaskbarCreated(); };
        }
        resumeTimer.Stop(); resumeTimer.Start();
    }

    // Explorer se ha reiniciado: hay barra de tareas e iconos nuevos y se han perdido las barras registradas.
    // Se actúa ya y otra vez a los 1,5 s, porque explorer tarda en crear los iconos del escritorio.
    static Timer explorerTimer;
    public static void OnTaskbarCreated()
    {
        if (explorerTimer == null)
        {
            explorerTimer = new Timer { Interval = 1500 };
            explorerTimer.Tick += delegate { explorerTimer.Stop(); ExplorerReiniciado(); };
        }
        ExplorerReiniciado();
        explorerTimer.Stop(); explorerTimer.Start();
    }

    static void ExplorerReiniciado()
    {
        try
        {
            foreach (var b in Bars) { b.Unregister(); b.Register(); }
            if (Sesion.Activa) { DiarioSesion.OcultarBarra(DiarioSesion.EstadoBarra()); DiarioSesion.MostrarIconos(false); }
            lastSig = ""; Retile(); Invalidate();
            Log.Write("Explorer reiniciado" + (Sesion.Activa ? ": barra de tareas e iconos ocultos de nuevo" : ""));
        }
        catch (Exception e) { Log.Error("explorer reiniciado", e); }
    }

    // Tras entrar o salir del modo sesión: los escritorios han cambiado por completo.
    public static void SesionCambio(string aviso)
    {
        if (Wallpaper.IsOurs()) Wallpaper.Apply(Ws.Current);
        lastSig = ""; Retile(); UpdateDecor();
        foreach (var b in Bars) b.AnimateWorkspace(Ws.Current);
        Invalidate();
        Osd(aviso, -1);
    }

    public static void Focus(IntPtr w)
    {
        int ws = Ws.WorkspaceOf(w);
        if (ws > 0 && ws != Ws.Current) SwitchTo(ws);
        if (Native.IsIconic(w)) Native.ShowWindow(w, 9);
        Native.SetForegroundWindow(w);
    }

    // ---------- eventos de ventanas ----------
    static void OnForeground(IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm)
    {
        if (obj != 0 || hwnd == IntPtr.Zero) return;
        if (Bars.Any(b => b.Handle == hwnd)) return;
        SetActive(hwnd);
        Title = Native.Title(hwnd);
        CheckFullscreen();
        decorTimer.Start();
        Invalidate();
    }

    static void SetActive(IntPtr hwnd)
    {
        if (lastActive != IntPtr.Zero && lastActive != hwnd && Native.IsWindow(lastActive) && Ws.IsManaged(lastActive))
            Native.Border(lastActive, Native.ColorRef(Theme.Inactive));
        if (Ws.IsManaged(hwnd)) { Native.Border(hwnd, Native.ColorRef(Ws.IsFloating(hwnd) || Ws.IsPinned(hwnd) ? Theme.Accent2 : Theme.Accent)); lastActive = hwnd; }
        else lastActive = IntPtr.Zero;
    }

    // Redimensionar con el ratón cambia el reparto; soltar una ventana sobre otra las intercambia.
    static void OnMoveSize(IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm)
    {
        if (ev != 0x000B || obj != 0 || !Ws.IsManaged(hwnd) || Ws.IsFloating(hwnd) || !Config.AutoTile) return;
        try
        {
            Rectangle before;
            if (!Tiler.Assigned.TryGetValue(hwnd, out before)) return;
            var now = Native.Frame(hwnd);
            var list = Ws.TileList();
            int layout = Config.LayoutFor(Ws.Current);
            if (Math.Abs(now.Width - before.Width) > 12 && (layout == 0 || layout == 4 || layout == 5) && list.Count > 1)
            {
                var area = Screen.FromHandle(hwnd).WorkingArea;
                double r = list.IndexOf(hwnd) == 0 ? now.Width / (double)area.Width : 1 - now.Width / (double)area.Width;
                if (layout == 5) r = now.Width / (double)area.Width;
                Config.Ratio = Math.Max(0.25, Math.Min(0.8, Math.Round(r, 2))); Config.Save();
            }
            else if (Math.Abs(now.X - before.X) > 20 || Math.Abs(now.Y - before.Y) > 20)
            {
                POINT p; Native.GetCursorPos(out p);
                var other = list.FirstOrDefault(h => h != hwnd && Native.Frame(h).Contains(p.X, p.Y));
                if (other != IntPtr.Zero) Ws.Swap(hwnd, other);
            }
            lastSig = ""; Retile();
        }
        catch (Exception e) { Log.Error("mover con ratón", e); }
    }

    // ---------- mosaico y decoración ----------
    // El título cambia sin eventos de ventana (pestañas, documentos): se refresca cada segundo, que es barato.
    static void RefreshTitle()
    {
        var fg = Native.GetForegroundWindow();
        if (Ws.IsManaged(fg)) Title = Native.Title(fg);
    }

    public static void Retile()
    {
        Ws.Refresh();
        AppIcons.Purge(Ws.All());
        var fg = Native.GetForegroundWindow();
        if (Ws.IsManaged(fg)) { Title = Native.Title(fg); if (fg != lastActive) SetActive(fg); }
        if (Config.AutoTile)
        {
            int layout = Config.LayoutFor(Ws.Current);
            string sig = Ws.Current + ":" + layout + ":" + Config.Gap + ":" + Config.Ratio + ":" + Config.SmartGaps + ":" + string.Join(",", Ws.TileList().Select(h => h.ToInt64().ToString()).ToArray());
            if (sig != lastSig)
            {
                lastSig = sig;
                var areas = new Dictionary<string, Rectangle>();
                foreach (var s in Screen.AllScreens) areas[s.DeviceName] = s.WorkingArea;
                Tiler.Tile(Ws.TileList(), layout, Config.Ratio, (int)(Config.Gap * S), areas);
            }
            if (layout == 2 && Ws.IsManaged(fg) && !Ws.IsFloating(fg))
                Native.SetWindowPos(fg, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
        CheckFullscreen();
        decorTimer.Start();
    }

    static void UpdateDecor()
    {
        try
        {
            var fg = Native.GetForegroundWindow();
            bool show = Ws.IsManaged(fg) && Native.IsWindowVisible(fg);
            ring.Follow(show ? fg : IntPtr.Zero, Ws.IsFloating(fg) || Ws.IsPinned(fg) ? Theme.Accent2 : Theme.Accent);
            if (Config.DimInactive && Config.LayoutFor(Ws.Current) != 2) dimmer.Update(Ws.TileList(), fg); else dimmer.HideAll();
        }
        catch (Exception e) { Log.Error("decoración", e); }
    }

    static void CheckFullscreen()
    {
        var fg = Native.GetForegroundWindow();
        foreach (var b in Bars)
        {
            bool fs = false;
            if (Config.HideOnFullscreen && fg != IntPtr.Zero && !Bars.Any(x => x.Handle == fg))
            {
                string c = Native.Class(fg);
                fs = c != "Progman" && c != "WorkerW" && Tiler.IsFullscreen(fg) && Screen.FromHandle(fg).DeviceName == b.Scr.DeviceName;
            }
            b.SetFullscreenHidden(fs);
        }
    }

    // ---------- estadísticas ----------
    static void Tick()
    {
        try
        {
            Cpu = GetCpu();
            var m = new MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (Native.GlobalMemoryStatusEx(ref m)) RamG = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
            Push(CpuHist, Cpu); Push(RamHist, (int)m.dwMemoryLoad);
            if (ticks % 5 == 0) { Net = GetNet(); DiskPct = GetDisk(); }
            NetSpeed = GetSpeed();
            Kbd = GetKbd();
            if (!volFly.Visible) Audio.Get(out VolPct, out VolMute);
            if (ticks % 2 == 0 && Config.HasModule("musica")) NowPlaying.Poll();
            if (ticks % 15 == 0) Radios.Poll(null);
            BatteryAlert();
            ticks++;
            // Los cambios de ventanas llegan por eventos (quickTimer); esto es solo la red de seguridad.
            if (ticks % 3 == 0) Retile(); else RefreshTitle();
            if (ticks % 30 == 0) Ws.SaveState();
            Invalidate();
        }
        catch (Exception e) { Log.Error("tick", e); }
    }

    static void Push(List<int> h, int v) { h.Add(v); if (h.Count > 40) h.RemoveAt(0); }

    static int GetCpu()
    {
        long i, k, u;
        if (!Native.GetSystemTimes(out i, out k, out u)) return Cpu;
        long di = i - pIdle, dt = (k - pKernel) + (u - pUser);
        pIdle = i; pKernel = k; pUser = u;
        return dt > 0 ? (int)Math.Round(100.0 * (dt - di) / dt) : Cpu;
    }

    static string GetNet()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                {
                    string ssid = Wifi.ConnectedSsid();
                    return string.IsNullOrEmpty(ssid) ? "wifi" : (ssid.Length > 16 ? ssid.Substring(0, 15) + "…" : ssid);
                }
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet) return L.T("cable", "wired");
        }
        catch { }
        return L.T("sin red", "offline");
    }

    // Las tarjetas activas se enumeran cada 5 s (enumerarlas es lo caro); las estadísticas se leen cada segundo.
    static NetworkInterface[] netIfs; static string netIfsSig = "";
    static string GetSpeed()
    {
        try
        {
            if (netIfs == null || ticks % 5 == 0)
            {
                var up = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
                string sig = string.Join("|", up.Select(n => n.Id).ToArray());
                if (sig != netIfsSig) { netIfsSig = sig; netRx = -1; } // otro conjunto de tarjetas: el total no es comparable
                netIfs = up;
            }
            long rx = 0, tx = 0;
            foreach (var ni in netIfs) { var s = ni.GetIPv4Statistics(); rx += s.BytesReceived; tx += s.BytesSent; }
            string r = netRx < 0 ? "" : "↓" + Human(rx - netRx) + " ↑" + Human(tx - netTx);
            netRx = rx; netTx = tx; return r;
        }
        catch { netIfs = null; netRx = -1; return ""; } // una tarjeta desapareció: volver a enumerar en el siguiente tick
    }

    static string Human(long b)
    {
        if (b < 0) b = 0;
        if (b < 1024) return b + "B";
        if (b < 1048576) return (b / 1024) + "K";
        return (b / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + "M";
    }

    static int GetDisk()
    {
        try { var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); return (int)Math.Round(100.0 * (d.TotalSize - d.AvailableFreeSpace) / d.TotalSize); }
        catch { return -1; }
    }

    static string GetKbd()
    {
        try
        {
            uint pid; uint th = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            int lang = Native.GetKeyboardLayout(th).ToInt32() & 0xFFFF;
            return new CultureInfo(lang).TwoLetterISOLanguageName.ToUpperInvariant();
        }
        catch { return ""; }
    }

    static void BatteryAlert()
    {
        var ps = SystemInformation.PowerStatus;
        if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 || ps.BatteryLifePercent > 1f) return;
        int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
        if (ps.PowerLineStatus == PowerLineStatus.Online) { lastBatAlert = 101; return; }
        foreach (int lvl in new[] { 15, 7 })
            if (pct <= lvl && lastBatAlert > lvl) { lastBatAlert = lvl; Osd(L.T("Batería baja: ", "Low battery: ") + pct + "%", pct); }
    }

    // ---------- configuración ----------
    public static void ApplyConfig(bool wallpaper)
    {
        try
        {
            L.En = Config.Language == "en";
            Theme.Apply(Config.ThemeName, Config.Accent);
            if (!Theme.Light) lastDarkTheme = Config.ThemeName;
            KeyHook.VolumeKeys = Config.VolumeOsd;
            foreach (var f in new Flyout[] { wifiFly, volFly, calFly, batFly, btFly, quick, settings }) f.Recolor();
            Launch.Recolor();
            if (Ws.Current > Config.Workspaces || Ws.All().Any(h => Ws.WorkspaceOf(h) > Config.Workspaces)) Ws.ClampWorkspaces();
            if (Config.HideTaskbar != taskbarHidden) SetTaskbarAutoHide(Config.HideTaskbar);
            foreach (var b in Bars) b.Reposition();
            if (Config.BarAutoHide) autoHide.Start(); else autoHide.Stop();
            foreach (var h in Ws.All()) if (Config.Corners != 0) Native.Corners(h, Config.Corners == 1 ? 1 : Config.Corners == 3 ? 3 : 2);
            SetActive(Native.GetForegroundWindow());
            SetWindowsMode(Theme.Light);
            if (wallpaper && Wallpaper.IsOurs())
            {
                Wallpaper.GenerateAll(); Wallpaper.Apply(Ws.Current);
                if (Config.LockScreen) LockScreenImage.Set(Wallpaper.FilePath);
            }
            lastSig = ""; Retile(); UpdateDecor(); Invalidate();
        }
        catch (Exception e) { Log.Error("aplicar ajustes", e); }
    }

    static void LiveReload()
    {
        if ((DateTime.Now - Config.LastSave).TotalMilliseconds < 900) { KeyBinds.Load(); return; }
        string theme = Config.ThemeName + Config.Accent + Config.WallpaperStyle + Config.WallpaperPerWs;
        Config.Load(); KeyBinds.Load();
        ApplyConfig(theme != Config.ThemeName + Config.Accent + Config.WallpaperStyle + Config.WallpaperPerWs);
        Osd(L.T("Ajustes aplicados", "Settings applied"), -1);
    }

    public static void ToggleLightDark()
    {
        if (Theme.Light) Config.ThemeName = lastDarkTheme == "Catppuccin" ? "Catppuccin" : (lastDarkTheme ?? "Mosaico");
        else Config.ThemeName = Config.ThemeName == "Catppuccin" ? "Latte" : "Mosaico claro";
        Config.Accent = ""; Config.Save(); ApplyConfig(true);
    }

    static void SetWindowsMode(bool light)
    {
        try
        {
            string k = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            object cur = Microsoft.Win32.Registry.GetValue(k, "AppsUseLightTheme", null);
            int v = light ? 1 : 0;
            if (cur is int && (int)cur == v) return;
            Microsoft.Win32.Registry.SetValue(k, "AppsUseLightTheme", v, Microsoft.Win32.RegistryValueKind.DWord);
            Microsoft.Win32.Registry.SetValue(k, "SystemUsesLightTheme", v, Microsoft.Win32.RegistryValueKind.DWord);
            IntPtr r; SendMessageTimeout(new IntPtr(0xffff), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 2000, out r);
        }
        catch { }
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);

    public static void ExportConfig()
    {
        using (var d = new SaveFileDialog { FileName = "mosaico-config.zip", Filter = "Zip|*.zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) })
            if (d.ShowDialog() == DialogResult.OK) Osd(ConfigIO.Export(d.FileName) ? L.T("Configuración exportada", "Configuration exported") : L.T("No se pudo exportar", "Export failed"), -1);
    }

    public static void ImportConfig()
    {
        using (var d = new OpenFileDialog { Filter = "Zip|*.zip" })
            if (d.ShowDialog() == DialogResult.OK)
            {
                if (ConfigIO.Import(d.FileName)) { Config.Load(); KeyBinds.Load(); ApplyConfig(true); Osd(L.T("Configuración importada", "Configuration imported"), -1); }
                else Osd(L.T("No se pudo importar", "Import failed"), -1);
            }
    }

    public static void Osd(string text, int pct) { try { osd.Show(text, pct); } catch { } }
    public static void ShowVolume(int pct, bool mute) { VolPct = pct; VolMute = mute; Invalidate(); }

    // SYSTEM_POWER_CAPABILITIES empieza con: PowerButtonPresent, SleepButtonPresent, LidPresent, SystemS1, S2, S3…
    [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] caps);
    public static bool SuspensionClasica()
    {
        try { var c = new byte[128]; if (!GetPwrCapabilities(c)) return true; return c[3] != 0 || c[4] != 0 || c[5] != 0; }
        catch { return true; }
    }

    public static void Power(string kind)
    {
        if (kind == "lock") { Native.LockWorkStation(); return; }
        if (kind == "sleep")
        {
            // Los portátiles con "modo de espera moderno" (S0) no tienen S1/S2/S3: SetSuspendState dice que sí y no
            // hace nada. Ahí se entra en espera apagando la pantalla, como con el botón de encendido. Se espera un
            // momento para que soltar el ratón o la tecla no la vuelva a encender.
            if (SuspensionClasica())
            {
                Log.Write("Suspender: suspensión clásica");
                try { Application.SetSuspendState(PowerState.Suspend, false, false); } catch (Exception e) { Log.Error("suspender", e); }
            }
            else
            {
                Log.Write("Suspender: espera moderna (S0); se apaga la pantalla");
                var t = new Timer { Interval = 900 };
                t.Tick += delegate { t.Stop(); t.Dispose(); Native.PostMessage(Primary.Handle, 0x0112, new IntPtr(0xF170), new IntPtr(2)); };   // WM_SYSCOMMAND, SC_MONITORPOWER, apagar
                t.Start();
            }
            return;
        }
        string q = kind == "off" ? L.T("¿Apagar el equipo?", "Shut down?") : kind == "reboot" ? L.T("¿Reiniciar el equipo?", "Restart?") : L.T("¿Cerrar la sesión?", "Sign out?");
        if (MessageBox.Show(q + "\n\n" + L.T("Guarda tu trabajo antes de continuar.", "Save your work first."), "Mosaico", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string args = kind == "off" ? "/s /t 0" : kind == "reboot" ? "/r /t 0" : "/l";
        Cleanup();
        Process.Start(new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false });
    }

    // ---------- barra de Windows ----------
    static void SetTaskbarAutoHide(bool hide)
    {
        var abd = new APPBARDATA(); abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = TrayHost.Explorer();
        if (origTaskbar < 0) origTaskbar = (int)Native.SHAppBarMessage(4, ref abd);
        abd.lParam = new IntPtr(hide ? (origTaskbar | 1) : origTaskbar);
        Native.SHAppBarMessage(10, ref abd);
        taskbarHidden = hide; lastSig = "";
    }

    // ---------- salida ----------
    public static void Cleanup()
    {
        if (cleaned) return; cleaned = true;
        try { TrayHost.Stop(); } catch { }   // primero: que las apps vuelvan a hablar solo con explorer
        try { timer.Stop(); quickTimer.Stop(); autoHide.Stop(); foreach (var hk in new[] { hFg, hWin, hMin, hLoc, hMove, hCloak, hMenu }) if (hk != IntPtr.Zero) Native.UnhookWinEvent(hk); } catch { }
        try { KeyHook.Stop(); ClipWatcher.Stop(); Brightness.StopWatch(); Notifs.Stop(); } catch { }
        try { Ws.SaveState(); Ws.RestoreAll(); } catch { }
        try { Sesion.Emergencia(); } catch { }   // modo sesión: todo vuelve a estar visible y la barra de tareas como estaba
        try { foreach (var h in Ws.All()) if (Native.IsWindow(h)) Native.Border(h, -1); } catch { }
        try { if (ring != null) ring.Hide(); if (dimmer != null) dimmer.HideAll(); } catch { }
        try { if (origTaskbar >= 0) { var abd = new APPBARDATA(); abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); abd.hWnd = TrayHost.Explorer(); abd.lParam = new IntPtr(origTaskbar); Native.SHAppBarMessage(10, ref abd); } } catch { }
        try { foreach (var b in Bars) b.Unregister(); } catch { }
    }

    public static void Quit() { Cleanup(); Application.Exit(); }

    public static void Restart()
    {
        Cleanup();
        try { Process.Start(Application.ExecutablePath, "--reinicio"); } catch { }
        Application.Exit();
    }
}

// ---------------- Barra (una por monitor) ----------------
class Bar : Form
{
    public readonly Screen Scr;
    readonly float S; readonly int H, ph;
    Font font, fontBold, small;
    readonly List<KeyValuePair<Rectangle, string>> hits = new List<KeyValuePair<Rectangle, string>>();
    readonly Dictionary<string, Rectangle> moduleRects = new Dictionary<string, Rectangle>();
    readonly CultureInfo ci;
    uint cbMsg; bool registered, fsHidden, autoShown;
    float wsPos;
    readonly Anim pillAnim = new Anim();
    List<IntPtr[]> groups = new List<IntPtr[]>();
    IntPtr hoverApp; readonly Timer hoverTimer = new Timer { Interval = 450 };
    List<TrayIcon> trayShown = new List<TrayIcon>(); int hoverTray = -1;
    readonly ToolTip trayTip = new ToolTip(); string tipShown;
    DateTime autoLeave = DateTime.MaxValue;
    readonly ContextMenuStrip menu = new ContextMenuStrip(), powerMenu = new ContextMenuStrip();
    public Rectangle BarBounds;

    public Bar(Screen scr)
    {
        Scr = scr; S = Shell.S;
        H = (int)Math.Round(36 * S); ph = (int)Math.Round(26 * S);
        ci = new CultureInfo(L.En ? "en-US" : "es-ES");
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true; Text = "Mosaico"; BackColor = Theme.Bar;
        font = Fonts.Make(9f); fontBold = Fonts.Make(9f, FontStyle.Bold); small = Fonts.Make(8f);
        wsPos = Shell.Ws.Current;
        hoverTimer.Tick += delegate
        {
            hoverTimer.Stop();
            if (hoverApp != IntPtr.Zero) { var r = AppRect(hoverApp); if (!r.IsEmpty) Shell.Thumb.ShowFor(hoverApp, RectangleToScreen(r)); }
        };
        BuildMenus();
        Reposition();
    }

    void BuildMenus()
    {
        menu.Renderer = new DarkRenderer(); powerMenu.Renderer = new DarkRenderer();
        menu.Font = font; powerMenu.Font = font;
        Func<string, string, ToolStripMenuItem> it = (t, a) => { var i = new ToolStripMenuItem(t); i.Click += delegate { Shell.RunAction(a); }; return i; };
        menu.Items.Add(it(L.T("Lanzador", "Launcher"), "lanzador"));
        menu.Items.Add(it(L.T("Vista general", "Overview"), "vista_general"));
        menu.Items.Add(it(L.T("Panel rápido", "Quick panel"), "panel_rapido"));
        menu.Items.Add(it(L.T("Ajustes de Mosaico", "Mosaico settings"), "ajustes"));
        menu.Items.Add(it(L.T("Atajos de teclado", "Keyboard shortcuts"), "atajos"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(it(L.T("Reordenar mosaico", "Re-tile"), "mosaico"));
        menu.Items.Add(it(L.T("Recargar ajustes", "Reload settings"), "recargar"));
        var ses = it(L.T("Entrar en el modo sesión", "Enter session mode"), "sesion");
        menu.Opening += delegate { ses.Text = Sesion.Activa ? L.T("Volver a Windows (salir del modo sesión)", "Back to Windows (leave session)") : L.T("Entrar en el modo sesión", "Enter session mode"); };
        menu.Items.Add(ses);
        menu.Items.Add(it(L.T("Salir de Mosaico", "Quit Mosaico"), "salir"));
        Func<string, string, ToolStripMenuItem> pw = (t, k) => { var i = new ToolStripMenuItem(t); i.Click += delegate { Shell.Power(k); }; return i; };
        powerMenu.Items.Add(pw(L.T("Bloquear", "Lock"), "lock"));
        powerMenu.Items.Add(pw(L.T("Suspender", "Sleep"), "sleep"));
        powerMenu.Items.Add(pw(L.T("Cerrar sesión", "Sign out"), "logoff"));
        powerMenu.Items.Add(new ToolStripSeparator());
        powerMenu.Items.Add(pw(L.T("Reiniciar", "Restart"), "reboot"));
        powerMenu.Items.Add(pw(L.T("Apagar", "Shut down"), "off"));
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x08000000; return cp; } }
    protected override bool ShowWithoutActivation { get { return true; } }

    int Margin2 { get { return Config.BarFloating ? (int)(8 * S) : 0; } }

    public void Reposition()
    {
        BackColor = Theme.Bar;
        Opacity = 1 - Config.BarTransparency / 100.0;
        var b = Scr.Bounds; int m = Margin2;
        BarBounds = Config.BarPosition == 1 ? new Rectangle(b.X + m, b.Bottom - m - H, b.Width - 2 * m, H) : new Rectangle(b.X + m, b.Y + m, b.Width - 2 * m, H);
        if (IsHandleCreated) Native.Corners(Handle, Config.BarFloating ? 2 : 1);
        if (Config.BarAutoHide) { Unregister(); if (!autoShown && Visible) Hide(); Bounds = BarBounds; }
        else { if (registered) SetPos(); else if (IsHandleCreated) Register(); if (!Visible && !fsHidden) Show(); }
        Invalidate();
    }

    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr info);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.Corners(Handle, Config.BarFloating ? 2 : 1);
        // Con permiso de accesibilidad Mosaico corre a un nivel superior y Windows bloquea los mensajes de los
        // programas normales. Se dejan pasar solo estos tres: --salir, --accion y el aviso de explorer reiniciado.
        foreach (var m in new[] { Program.QuitMsg, Program.ActionMsg, TaskbarCreatedMsg })
            try { ChangeWindowMessageFilterEx(Handle, m, 1, IntPtr.Zero); } catch { }
    }

    public void Register()
    {
        if (registered || Config.BarAutoHide) return;
        cbMsg = Native.RegisterWindowMessage("MosaicoAppBarMsg");
        var abd = NewAbd(); abd.uCallbackMessage = cbMsg;
        Native.SHAppBarMessage(0, ref abd); registered = true;
        SetPos();
    }

    public void Unregister()
    {
        if (!registered) return;
        try { var abd = NewAbd(); Native.SHAppBarMessage(1, ref abd); } catch { }
        registered = false;
    }

    APPBARDATA NewAbd() { var a = new APPBARDATA(); a.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); a.hWnd = Handle; return a; }

    void SetPos()
    {
        var abd = NewAbd(); var sb = Scr.Bounds; int reserve = H + Margin2;
        abd.uEdge = (uint)(Config.BarPosition == 1 ? 3 : 1);
        abd.rc.Left = sb.Left; abd.rc.Right = sb.Right;
        if (Config.BarPosition == 1) { abd.rc.Bottom = sb.Bottom; abd.rc.Top = sb.Bottom - reserve; }
        else { abd.rc.Top = sb.Top; abd.rc.Bottom = sb.Top + reserve; }
        Native.SHAppBarMessage(2, ref abd);
        if (Config.BarPosition == 1) abd.rc.Top = abd.rc.Bottom - reserve; else abd.rc.Bottom = abd.rc.Top + reserve;
        Native.SHAppBarMessage(3, ref abd);
        int m = Margin2;
        BarBounds = Config.BarPosition == 1 ? new Rectangle(abd.rc.Left + m, abd.rc.Bottom - m - H, abd.rc.Right - abd.rc.Left - 2 * m, H)
                                            : new Rectangle(abd.rc.Left + m, abd.rc.Top + m, abd.rc.Right - abd.rc.Left - 2 * m, H);
        Bounds = BarBounds;
    }

    static readonly uint TaskbarCreatedMsg = Native.RegisterWindowMessage("TaskbarCreated");

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)Program.QuitMsg) { Shell.Quit(); return; }
        if (m.Msg == (int)Program.ActionMsg) { int i = m.WParam.ToInt32(); if (i >= 0 && i < Actions.Names.Length) Shell.RunAction(Actions.Names[i]); return; }
        if (registered && m.Msg == (int)cbMsg && m.WParam.ToInt32() == 1) SetPos();
        // El TaskbarCreated que manda la bandeja de Mosaico al arrancar no es un reinicio de explorer.
        if (m.Msg == (int)TaskbarCreatedMsg && DateTime.Now > TrayHost.IgnoreTaskbarCreatedUntil) Shell.OnTaskbarCreated();
        base.WndProc(ref m);
    }

    public void SetFullscreenHidden(bool hide)
    {
        if (hide == fsHidden) return;
        fsHidden = hide;
        if (hide) { if (Visible) Hide(); }
        else if (!Config.BarAutoHide) { Show(); Invalidate(); }
    }

    // ---- ocultación automática ----
    public void AutoHideStep()
    {
        if (!Config.BarAutoHide || fsHidden) return;
        POINT p; Native.GetCursorPos(out p);
        var b = Scr.Bounds;
        bool atEdge = p.X >= b.Left && p.X < b.Right && (Config.BarPosition == 1 ? p.Y >= b.Bottom - 2 : p.Y <= b.Top + 1);
        bool over = BarBounds.Contains(p.X, p.Y);
        if (!autoShown && atEdge) { autoShown = true; Bounds = BarBounds; Show(); Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); autoLeave = DateTime.MaxValue; }
        else if (autoShown && !over && !Shell.AnyFlyoutVisible() && !menu.Visible && !powerMenu.Visible)
        {
            if (autoLeave == DateTime.MaxValue) autoLeave = DateTime.Now;
            else if ((DateTime.Now - autoLeave).TotalMilliseconds > 600) { autoShown = false; Hide(); }
        }
        else autoLeave = DateTime.MaxValue;
    }

    public void AnimateWorkspace(int n)
    {
        float from = wsPos;
        pillAnim.Start(160, p => { wsPos = from + (n - from) * (float)p; Invalidate(); }, null);
    }

    public Rectangle ModuleRect(string m) { Rectangle r; return moduleRects.TryGetValue(m, out r) ? RectangleToScreen(r) : Rectangle.Empty; }

    Rectangle AppRect(IntPtr h)
    {
        for (int i = 0; i < groups.Count; i++) if (groups[i].Contains(h)) foreach (var kv in hits) if (kv.Value == "app:" + i) return kv.Key;
        return Rectangle.Empty;
    }

    // ---------------- dibujo ----------------
    static void FillRound(Graphics g, Rectangle r, int rad, Color c) { UI.Round(g, r, rad, c); }

    Rectangle Pill(Graphics g, int x, int w, bool right, string code)
    {
        var r = new Rectangle(right ? x - w : x, (H - ph) / 2, w, ph);
        FillRound(g, r, (int)(7 * S), Theme.Pill);
        if (code != null) { hits.Add(new KeyValuePair<Rectangle, string>(r, code)); moduleRects[code] = r; }
        return r;
    }

    Size Measure(Graphics g, string t, Font f) { return TextRenderer.MeasureText(g, t, f, Size.Empty, TextFormatFlags.NoPadding); }
    void Txt(Graphics g, string t, Font f, int x, Color c) { var sz = Measure(g, t, f); TextRenderer.DrawText(g, t, f, new Point(x, H / 2 - sz.Height / 2), c, Theme.Pill, TextFormatFlags.NoPadding); }

    int TextPill(Graphics g, int x, bool right, string code, string label, string value, Action<Graphics, PointF> icon, List<int> spark, Color? valueColor)
    {
        int pad = (int)(11 * S), gap = (int)(6 * S), iw = icon != null ? (int)(18 * S) : 0, sw = spark != null && Config.Sparklines ? (int)(30 * S) : 0;
        var ls = label.Length > 0 ? Measure(g, label, font) : Size.Empty; var vs = Measure(g, value, font);
        int w = pad + iw + (iw > 0 ? gap : 0) + (ls.Width > 0 ? ls.Width + gap : 0) + vs.Width + (sw > 0 ? gap + sw : 0) + pad;
        var r = Pill(g, x, w, right, code);
        int cx = r.X + pad;
        if (icon != null) { icon(g, new PointF(cx + iw / 2f, H / 2f)); cx += iw + gap; }
        if (ls.Width > 0) { Txt(g, label, font, cx, Theme.Muted); cx += ls.Width + gap; }
        Txt(g, value, font, cx, valueColor ?? Theme.Text); cx += vs.Width + gap;
        if (sw > 0 && spark.Count > 1)
        {
            float top = r.Y + 6 * S, bot = r.Bottom - 6 * S, step = sw / 39f;
            var pts = new List<PointF>(); int start = Math.Max(0, spark.Count - 40);
            for (int i = start; i < spark.Count; i++) pts.Add(new PointF(cx + (i - start) * step, bot - (bot - top) * Math.Min(100, spark[i]) / 100f));
            using (var p = new Pen(Color.FromArgb(200, Theme.Accent), 1.3f * S)) g.DrawLines(p, pts.ToArray());
        }
        return right ? r.X - (int)(6 * S) : r.Right + (int)(6 * S);
    }

    int IconPill(Graphics g, int x, bool right, string code, Action<Graphics, PointF> icon)
    {
        int w = (int)(34 * S);
        var r = Pill(g, x, w, right, code);
        icon(g, new PointF(r.X + w / 2f, H / 2f));
        return right ? r.X - (int)(6 * S) : r.Right + (int)(6 * S);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Bar);
        hits.Clear(); moduleRects.Clear();
        int sp = (int)(6 * S);
        var left = Config.ModulesLeft.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var center = Config.ModulesCenter.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var right = Config.ModulesRight.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        bool titleLeft = left.Remove("titulo");

        int x = (int)(8 * S);
        foreach (var m in left) x = Module(g, m, x, false);
        int xr = Width - (int)(8 * S);
        for (int i = right.Count - 1; i >= 0; i--) xr = Module(g, right[i], xr, true);
        int cStart = xr;
        if (center.Count > 0)
        {
            using (var tmp = new Bitmap(1, 1)) { }
            int cx = Width / 2;
            // reloj centrado (o el primer módulo central)
            int cw = CenterWidth(g, center[0]);
            int x0 = Math.Max(x, Math.Min(cx - cw / 2, xr - cw));
            Module(g, center[0], x0, false);
            cStart = x0;
        }
        if (titleLeft) TitlePill(g, x, cStart - sp * 2);
    }

    int CenterWidth(Graphics g, string m)
    {
        if (m == "reloj") return Measure(g, Clock(), fontBold).Width + (int)(24 * S);
        return (int)(120 * S);
    }

    string Clock() { return DateTime.Now.ToString(L.En ? "ddd MMM d  HH:mm" : "ddd d MMM  HH:mm", ci).Replace(".", ""); }

    void TitlePill(Graphics g, int x, int maxRight)
    {
        var fg = Native.GetForegroundWindow();
        string t = hoverApp != IntPtr.Zero && Native.IsWindow(hoverApp) ? Native.Title(hoverApp) : Shell.Title;
        if (string.IsNullOrEmpty(t)) return;
        if (hoverApp == IntPtr.Zero)
        {
            if (Shell.Ws.IsPinned(fg)) t += L.T("  · fijada", "  · pinned");
            else if (Shell.Ws.IsFloating(fg)) t += L.T("  · flotante", "  · floating");
        }
        int tw = Math.Min(maxRight - x, Measure(g, t, font).Width + (int)(24 * S));
        if (tw < (int)(60 * S)) return;
        var r = Pill(g, x, tw, false, "titulo");
        TextRenderer.DrawText(g, t, font, new Rectangle(r.X + (int)(12 * S), r.Y, r.Width - (int)(24 * S), r.Height), Theme.Muted, Theme.Pill,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    int Module(Graphics g, string m, int x, bool right)
    {
        switch (m)
        {
            case "logo": return IconPill(g, x, right, "logo", DrawLogo);
            case "escritorios": return Workspaces(g, x, right);
            case "diseno": return IconPill(g, x, right, "diseno", DrawLayout);
            case "apps": return AppsModule(g, x, right);
            case "bandeja": return TrayModule(g, x, right);
            case "reloj":
                {
                    string c = Clock(); int w = Measure(g, c, fontBold).Width + (int)(24 * S);
                    var r = Pill(g, x, w, right, "reloj");
                    TextRenderer.DrawText(g, c, fontBold, r, Theme.Text, Theme.Pill, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    return right ? r.X - (int)(6 * S) : r.Right + (int)(6 * S);
                }
            case "musica":
                {
                    if (!NowPlaying.Available) return x;
                    string t = NowPlaying.Title + (NowPlaying.Artist.Length > 0 ? " — " + NowPlaying.Artist : "");
                    if (t.Length > 34) t = t.Substring(0, 33) + "…";
                    return TextPill(g, x, right, "musica", "", t, DrawNote, null, NowPlaying.Playing ? (Color?)null : Theme.Muted);
                }
            case "cpu": return TextPill(g, x, right, "cpu", "CPU", Shell.Cpu + "%", null, Shell.CpuHist, null);
            case "ram": return TextPill(g, x, right, "ram", "RAM", Shell.RamG.ToString("0.0", CultureInfo.InvariantCulture) + "G", null, Shell.RamHist, null);
            case "disco": return Shell.DiskPct < 0 ? x : TextPill(g, x, right, "disco", L.T("DISCO", "DISK"), Shell.DiskPct + "%", null, null, null);
            case "velocidad": return Shell.NetSpeed.Length == 0 ? x : TextPill(g, x, right, "velocidad", "", Shell.NetSpeed, null, null, null);
            case "red": return TextPill(g, x, right, "red", "", Shell.Net, DrawWifi, null, null);
            case "bluetooth": return Radios.Bluetooth < 0 ? x : IconPill(g, x, right, "bluetooth", DrawBt);
            case "teclado": return Shell.Kbd.Length == 0 ? x : TextPill(g, x, right, "teclado", "", Shell.Kbd, null, null, null);
            case "bateria":
                {
                    var ps = SystemInformation.PowerStatus;
                    if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 || ps.BatteryLifePercent > 1f) return x;
                    int pct = (int)Math.Round(ps.BatteryLifePercent * 100); bool ac = ps.PowerLineStatus == PowerLineStatus.Online;
                    return TextPill(g, x, right, "bateria", "BAT", pct + "%" + (ac ? " +" : ""), null, null, pct <= 15 && !ac ? (Color?)Theme.Warn : null);
                }
            case "volumen": return TextPill(g, x, right, "volumen", "", Shell.VolPct < 0 ? "--" : Shell.VolMute ? "mute" : Shell.VolPct + "%", DrawVolume, null, null);
            case "panel": return IconPill(g, x, right, "panel", DrawPanel);
            case "energia": return IconPill(g, x, right, "energia", DrawPower);
        }
        return x;
    }

    int Workspaces(Graphics g, int x, bool right)
    {
        int n = Config.Workspaces, ig = (int)(2 * S), ip = (int)(4 * S);
        var widths = new int[n + 1]; int total = ip * 2;
        for (int i = 1; i <= n; i++)
        {
            string name = Config.WsName(i);
            widths[i] = Math.Max((int)(24 * S), Measure(g, name, fontBold).Width + (int)(14 * S));
            total += widths[i] + (i < n ? ig : 0);
        }
        var wr = Pill(g, x, total, right, null);
        int iy = wr.Y + (int)(3 * S), ih = wr.Height - (int)(6 * S);
        var xs = new float[n + 2]; float cxp = wr.X + ip;
        for (int i = 1; i <= n; i++) { xs[i] = cxp; cxp += widths[i] + ig; }
        int lo = Math.Max(1, Math.Min(n, (int)Math.Floor(wsPos))), hi = Math.Min(n, lo + 1); float fr = Math.Max(0, Math.Min(1, wsPos - lo));
        float hx = xs[lo] + (xs[hi] - xs[lo]) * fr, hw = widths[lo] + (widths[hi] - widths[lo]) * fr;
        FillRound(g, Rectangle.Round(new RectangleF(hx, iy, hw, ih)), (int)(5 * S), Theme.Accent);
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            for (int i = 1; i <= n; i++)
            {
                var r = new Rectangle((int)xs[i], iy, widths[i], ih);
                bool onHl = Math.Abs(wsPos - i) < 0.5f;
                int cnt = Shell.Ws.Count(i);
                Color fc = onHl ? Theme.OnAccent : (cnt > 0 ? Theme.Text : Theme.Muted);
                var tr = cnt > 0 ? new Rectangle(r.X, r.Y - (int)(2 * S), r.Width, r.Height) : r;
                using (var b = new SolidBrush(fc)) g.DrawString(Config.WsName(i), fontBold, b, tr, sf);
                int dots = Math.Min(3, cnt);
                if (dots > 0)
                {
                    float d = 2.6f * S, gd = 2.2f * S, tot = dots * d + (dots - 1) * gd, dx = r.X + (r.Width - tot) / 2f, dy = r.Bottom - d - 2.2f * S;
                    using (var b = new SolidBrush(onHl ? Theme.OnAccent : Theme.Accent)) for (int k = 0; k < dots; k++) g.FillEllipse(b, dx + k * (d + gd), dy, d, d);
                }
                hits.Add(new KeyValuePair<Rectangle, string>(r, "ws:" + i));
            }
        moduleRects["escritorios"] = wr;
        return right ? wr.X - (int)(6 * S) : wr.Right + (int)(6 * S);
    }

    int AppsModule(Graphics g, int x, bool right)
    {
        var apps = Shell.Ws.CurrentApps().Where(h => Screen.FromHandle(h).DeviceName == Scr.DeviceName || (Scr.Primary && Screen.AllScreens.Length == 1)).ToList();
        groups = apps.GroupBy(h => Rules.ProcessName(h)).Select(gr => gr.ToArray()).ToList();
        if (groups.Count == 0) return x;
        IntPtr fg = Native.GetForegroundWindow();
        int slot = (int)(30 * S), apad = (int)(5 * S), shown = Math.Min(groups.Count, 12);
        var ar = Pill(g, x, apad * 2 + shown * slot, right, null);
        for (int i = 0; i < shown; i++)
        {
            var grp = groups[i];
            var sr = new Rectangle(ar.X + apad + i * slot, ar.Y, slot, ar.Height);
            bool act = grp.Contains(fg), min = grp.All(Native.IsIconic), hot = grp.Contains(hoverApp);
            if (act || hot) FillRound(g, Rectangle.Inflate(sr, -(int)(2 * S), -(int)(3 * S)), (int)(5 * S), Theme.Sel);
            float isz = 18 * S;
            var h = act ? fg : grp[0];
            AppIcons.Draw(g, h, new RectangleF(sr.X + (slot - isz) / 2f, sr.Y + (sr.Height - isz) / 2f - S, isz, isz), min, small);
            if (grp.Length > 1)
            {
                var br = new RectangleF(sr.Right - 12 * S, sr.Y + 2 * S, 11 * S, 11 * S);
                using (var b = new SolidBrush(Theme.Accent2)) g.FillEllipse(b, br);
                UI.Str(g, grp.Length.ToString(), Fonts.Make(6f, FontStyle.Bold), br, Theme.OnAccent, StringAlignment.Center);
            }
            if (act) FillRound(g, new Rectangle(sr.X + slot / 2 - (int)(7 * S), sr.Bottom - (int)(4 * S), (int)(14 * S), Math.Max(2, (int)(2 * S))), (int)S, Theme.Accent);
            hits.Add(new KeyValuePair<Rectangle, string>(sr, "app:" + i));
        }
        moduleRects["apps"] = ar;
        return right ? ar.X - (int)(6 * S) : ar.Right + (int)(6 * S);
    }

    // Bandeja del sistema (solo con la bandeja de Mosaico activa, es decir, en el modo sesión).
    int TrayModule(Graphics g, int x, bool right)
    {
        trayShown = TrayHost.Visible();
        if (trayShown.Count == 0) return x;
        int slot = (int)(26 * S), pad = (int)(6 * S), shown = Math.Min(trayShown.Count, 16);
        var r = Pill(g, x, pad * 2 + shown * slot, right, null);
        float isz = 16 * S;
        var screenRects = new List<Rectangle>();
        for (int i = 0; i < shown; i++)
        {
            var sr = new Rectangle(r.X + pad + i * slot, r.Y, slot, r.Height);
            if (this == Shell.Primary) screenRects.Add(RectangleToScreen(sr));
            if (i == hoverTray) FillRound(g, Rectangle.Inflate(sr, -(int)(2 * S), -(int)(3 * S)), (int)(5 * S), Theme.Sel);
            try
            {
                using (var ico = Icon.FromHandle(trayShown[i].Icon))
                    g.DrawIcon(ico, new Rectangle((int)(sr.X + (slot - isz) / 2), (int)(sr.Y + (sr.Height - isz) / 2), (int)isz, (int)isz));
            }
            catch { }
            hits.Add(new KeyValuePair<Rectangle, string>(sr, "tray:" + i));
        }
        moduleRects["bandeja"] = r;
        if (this == Shell.Primary) TrayHost.SetRects(trayShown.Take(shown).ToList(), screenRects);
        return right ? r.X - (int)(6 * S) : r.Right + (int)(6 * S);
    }

    // ---- iconos ----
    void DrawLogo(Graphics g, PointF c)
    {
        float r = 7 * S;
        var rombo = new[] { new PointF(c.X, c.Y - r), new PointF(c.X + r, c.Y), new PointF(c.X, c.Y + r), new PointF(c.X - r, c.Y) };
        using (var p = new Pen(Theme.Accent, 2f * S) { LineJoin = LineJoin.Round })
        {
            if (Sesion.Activa) using (var f = new SolidBrush(Theme.Accent)) g.FillPolygon(f, rombo);   // modo sesión: rombo relleno
            g.DrawPolygon(p, rombo);
        }
        using (var b = new SolidBrush(Sesion.Activa ? Theme.Pill : Theme.Accent)) g.FillEllipse(b, c.X - 2 * S, c.Y - 2 * S, 4 * S, 4 * S);
    }

    void DrawLayout(Graphics g, PointF c)
    {
        int l = Config.LayoutFor(Shell.Ws.Current);
        float w = 14 * S, h = 11 * S, x = c.X - w / 2, y = c.Y - h / 2, gp = 1.6f * S;
        using (var b = new SolidBrush(Theme.Muted)) using (var a = new SolidBrush(Theme.Accent))
        {
            switch (l)
            {
                case 0: g.FillRectangle(a, x, y, w * 0.55f, h); g.FillRectangle(b, x + w * 0.55f + gp, y, w * 0.45f - gp, (h - gp) / 2); g.FillRectangle(b, x + w * 0.55f + gp, y + (h + gp) / 2, w * 0.45f - gp, (h - gp) / 2); break;
                case 1: { float cw = (w - 2 * gp) / 3; for (int i = 0; i < 3; i++) g.FillRectangle(i == 0 ? a : b, x + i * (cw + gp), y, cw, h); break; }
                case 2: g.FillRectangle(b, x + 2 * S, y - 1.5f * S, w - 2 * S, h - 2 * S); g.FillRectangle(a, x, y + 1.5f * S, w - 2 * S, h - 1.5f * S); break;
                case 3: { float cw = (w - gp) / 2, chh = (h - gp) / 2; g.FillRectangle(a, x, y, cw, chh); g.FillRectangle(b, x + cw + gp, y, cw, chh); g.FillRectangle(b, x, y + chh + gp, cw, chh); g.FillRectangle(b, x + cw + gp, y + chh + gp, cw, chh); break; }
                case 4: g.FillRectangle(a, x, y, w * 0.5f, h); g.FillRectangle(b, x + w * 0.5f + gp, y, w * 0.5f - gp, h * 0.5f); g.FillRectangle(b, x + w * 0.5f + gp, y + h * 0.5f + gp, w * 0.25f - gp, h * 0.5f - gp); g.FillRectangle(b, x + w * 0.75f + gp, y + h * 0.5f + gp, w * 0.25f - gp, h * 0.5f - gp); break;
                case 5: g.FillRectangle(b, x, y, w * 0.22f, h); g.FillRectangle(a, x + w * 0.22f + gp, y, w * 0.56f - 2 * gp, h); g.FillRectangle(b, x + w * 0.78f, y, w * 0.22f, h); break;
                default: { float rh = (h - 2 * gp) / 3; for (int i = 0; i < 3; i++) g.FillRectangle(i == 0 ? a : b, x, y + i * (rh + gp), w, rh); break; }
            }
        }
    }

    void DrawWifi(Graphics g, PointF c)
    {
        using (var p = new Pen(Theme.Accent, 1.8f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            float by = c.Y + 5 * S;
            foreach (float rad in new[] { 4f, 7.5f }) { float rr = rad * S; g.DrawArc(p, c.X - rr, by - rr, rr * 2, rr * 2, 225, 90); }
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, c.X - 1.3f * S, by - 1.3f * S, 2.6f * S, 2.6f * S);
        }
    }

    void DrawBt(Graphics g, PointF c)
    {
        Color col = Radios.Bluetooth == 1 ? Theme.Accent : Theme.Muted; float s = S;
        using (var p = new Pen(col, 1.6f * s) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(p, new[] { new PointF(c.X - 4 * s, c.Y - 3.5f * s), new PointF(c.X + 4 * s, c.Y + 3.5f * s), new PointF(c.X, c.Y + 7 * s), new PointF(c.X, c.Y - 7 * s), new PointF(c.X + 4 * s, c.Y - 3.5f * s), new PointF(c.X - 4 * s, c.Y + 3.5f * s) });
    }

    void DrawVolume(Graphics g, PointF c)
    {
        float s = S, x = c.X - 2 * s; Color col = Shell.VolMute ? Theme.Muted : Theme.Accent;
        using (var b = new SolidBrush(col))
            g.FillPolygon(b, new[] { new PointF(x - 5 * s, c.Y - 2.5f * s), new PointF(x - 2 * s, c.Y - 2.5f * s), new PointF(x + 2 * s, c.Y - 6 * s), new PointF(x + 2 * s, c.Y + 6 * s), new PointF(x - 2 * s, c.Y + 2.5f * s), new PointF(x - 5 * s, c.Y + 2.5f * s) });
        using (var p = new Pen(col, 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            if (Shell.VolMute) { g.DrawLine(p, x + 4.5f * s, c.Y - 2.5f * s, x + 9.5f * s, c.Y + 2.5f * s); g.DrawLine(p, x + 4.5f * s, c.Y + 2.5f * s, x + 9.5f * s, c.Y - 2.5f * s); }
            else { g.DrawArc(p, x - 2 * s, c.Y - 5 * s, 10 * s, 10 * s, -45, 90); g.DrawArc(p, x - 5 * s, c.Y - 8.5f * s, 17 * s, 17 * s, -45, 90); }
        }
    }

    void DrawNote(Graphics g, PointF c)
    {
        float s = S;
        using (var b = new SolidBrush(Theme.Accent))
        {
            g.FillEllipse(b, c.X - 6 * s, c.Y + 2 * s, 5.5f * s, 4.5f * s);
            g.FillRectangle(b, c.X - 1.3f * s, c.Y - 7 * s, 1.6f * s, 11 * s);
            g.FillPolygon(b, new[] { new PointF(c.X - 0.5f * s, c.Y - 7 * s), new PointF(c.X + 5 * s, c.Y - 5 * s), new PointF(c.X + 5 * s, c.Y - 2.5f * s), new PointF(c.X - 0.5f * s, c.Y - 4.5f * s) });
        }
    }

    void DrawPanel(Graphics g, PointF c)
    {
        float s = S;
        using (var p = new Pen(Theme.Accent, 1.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            for (int i = -1; i <= 1; i++)
            {
                float y = c.Y + i * 4.5f * s, k = c.X + (i == 0 ? 3 : -3) * s;
                g.DrawLine(p, c.X - 7 * s, y, c.X + 7 * s, y);
                using (var b = new SolidBrush(Theme.Pill)) g.FillEllipse(b, k - 2.4f * s, y - 2.4f * s, 4.8f * s, 4.8f * s);
                g.DrawEllipse(p, k - 2 * s, y - 2 * s, 4 * s, 4 * s);
            }
    }

    void DrawPower(Graphics g, PointF c)
    {
        float r = 6.5f * S;
        using (var p = new Pen(Theme.Accent, 2f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        { g.DrawArc(p, c.X - r, c.Y - r + S, r * 2, r * 2, 305, 290); g.DrawLine(p, c.X, c.Y - r, c.X, c.Y - 0.5f * S); }
    }

    // ---------------- ratón ----------------
    string HitAt(Point p, out Rectangle r)
    {
        foreach (var h in hits) if (h.Key.Contains(p)) { r = h.Key; return h.Value; }
        r = Rectangle.Empty; return null;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Rectangle r; string code = HitAt(e.Location, out r);
        if (code != null && code.StartsWith("tray:"))
        {
            int i = int.Parse(code.Substring(5));
            if (i < trayShown.Count && e.Button != MouseButtons.Middle) TrayHost.Click(trayShown[i], e.Button == MouseButtons.Left, Cursor.Position);
            return;
        }
        if (code != null && code.StartsWith("app:"))
        {
            var grp = groups[int.Parse(code.Substring(4))];
            var fg = Native.GetForegroundWindow();
            if (e.Button == MouseButtons.Middle) { var t = grp.Contains(fg) ? fg : grp[0]; Native.PostMessage(t, 0x10, IntPtr.Zero, IntPtr.Zero); }
            else if (e.Button == MouseButtons.Left)
            {
                if (grp.Length == 1)
                {
                    var w = grp[0];
                    if (Native.IsIconic(w)) { Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); }
                    else if (w == fg) Native.ShowWindow(w, 6);
                    else Native.SetForegroundWindow(w);
                }
                else
                {   // varias ventanas de la misma app: ir pasando de una a otra
                    int i = Array.IndexOf(grp, fg); var w = grp[(i + 1) % grp.Length];
                    if (Native.IsIconic(w)) Native.ShowWindow(w, 9);
                    Native.SetForegroundWindow(w);
                }
            }
            else menu.Show(this, e.Location);
            Shell.Thumb.HidePopup();
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            if (code == "diseno") { Shell.CycleLayout(-1); return; }
            if (code == "musica") { Media.PlayPause(); NowPlaying.Poll(); return; }
            menu.Show(this, e.Location); return;
        }
        if (e.Button == MouseButtons.Middle && code == "musica") { Media.Next(); return; }
        if (code == null) return;
        if (code.StartsWith("ws:")) { Shell.SwitchTo(int.Parse(code.Substring(3))); return; }
        switch (code)
        {
            case "logo": Shell.Launch.Toggle(); break;
            case "diseno": Shell.CycleLayout(1); break;
            case "energia": powerMenu.Show(this, new Point(r.Right - powerMenu.PreferredSize.Width, Config.BarPosition == 1 ? -powerMenu.PreferredSize.Height : H)); break;
            case "teclado":
                Native.keybd_event(0x5B, 0, 0, UIntPtr.Zero); Native.keybd_event(0x20, 0, 0, UIntPtr.Zero);
                Native.keybd_event(0x20, 0, 2, UIntPtr.Zero); Native.keybd_event(0x5B, 0, 2, UIntPtr.Zero); break;
            case "cpu": case "ram": case "disco": UI.Open("taskmgr"); break;
            case "titulo": Shell.RunAction("ventanas"); break;
            default: Shell.OpenFly(code, RectangleToScreen(r)); break;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Rectangle r; string code = HitAt(e.Location, out r);
        int ti = code != null && code.StartsWith("tray:") ? int.Parse(code.Substring(5)) : -1;
        if (ti != hoverTray) { hoverTray = ti; Invalidate(); }
        string tip = ti >= 0 && ti < trayShown.Count ? trayShown[ti].Tip : null;
        if (tip != tipShown)
        {
            tipShown = tip;
            if (!string.IsNullOrEmpty(tip)) trayTip.Show(tip, this, r.X, Config.BarPosition == 1 ? -(int)(30 * S) : H + (int)(4 * S), 5000);
            else trayTip.Hide(this);
        }
        IntPtr h = IntPtr.Zero;
        if (code != null && code.StartsWith("app:")) { var grp = groups[int.Parse(code.Substring(4))]; var fg = Native.GetForegroundWindow(); h = grp.Contains(fg) ? fg : grp[0]; }
        if (h != hoverApp)
        {
            hoverApp = h; Invalidate();
            hoverTimer.Stop();
            if (h != IntPtr.Zero) hoverTimer.Start(); else Shell.Thumb.HidePopup();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hoverTimer.Stop(); Shell.Thumb.HidePopup();
        if (hoverApp != IntPtr.Zero) { hoverApp = IntPtr.Zero; Invalidate(); }
        if (tipShown != null) { tipShown = null; trayTip.Hide(this); }
        if (hoverTray >= 0) { hoverTray = -1; Invalidate(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Rectangle r; string code = HitAt(e.Location, out r);
        if (code == "volumen") { Audio.Step(e.Delta > 0 ? 2 : -2); Audio.Get(out Shell.VolPct, out Shell.VolMute); Shell.Invalidate(); }
        else if (code != null && code.StartsWith("ws:") || moduleRects.ContainsKey("escritorios") && moduleRects["escritorios"].Contains(e.Location))
            Shell.RunAction(e.Delta > 0 ? "escritorio_anterior" : "escritorio_siguiente");
        else if (code == "musica") { if (e.Delta > 0) Media.Previous(); else Media.Next(); }
    }
}

// ---------------- Menús contextuales oscuros ----------------
class DarkColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
    public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
    public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
    public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
    public override Color MenuBorder { get { return Theme.Line; } }
    public override Color MenuItemBorder { get { return Theme.Sel; } }
    public override Color MenuItemSelected { get { return Theme.Sel; } }
    public override Color MenuItemSelectedGradientBegin { get { return Theme.Sel; } }
    public override Color MenuItemSelectedGradientEnd { get { return Theme.Sel; } }
    public override Color SeparatorDark { get { return Theme.Line; } }
    public override Color SeparatorLight { get { return Theme.Surface; } }
}

class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors()) { }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Selected ? Theme.Accent : Theme.Text; base.OnRenderItemText(e); }
}
