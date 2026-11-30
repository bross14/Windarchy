// Notificaciones con el estilo de Mosaico (arriba a la derecha, bajo la barra, como mako en Hyprland).
// Mosaico lee las notificaciones de Windows con UserNotificationListener (funciona sin empaquetar: Windows responde
// "Allowed") y las muestra él mismo. Para no verlas dos veces, en Windows se activa "No molestar": Windows deja de
// mostrar sus avisos pero las notificaciones siguen llegando al centro de notificaciones, de donde las lee Mosaico.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

class NotifItem { public uint Id; public string App = "", Title = "", Body = "", Aumid = ""; }

static class Notifs
{
    static Thread hilo; static volatile bool parar;
    static readonly HashSet<uint> vistas = new HashSet<uint>();
    static readonly List<NotifPopup> abiertas = new List<NotifPopup>();

    public static void Start()
    {
        if (hilo != null) return;
        parar = false;
        hilo = new Thread(Bucle) { IsBackground = true, Name = "Notificaciones" };
        hilo.Start();
    }

    public static void Stop() { parar = true; }

    // Diferencia pura (se prueba en --pruebas): ids nuevos en el orden en que llegan.
    public static List<uint> Nuevas(HashSet<uint> vistasAntes, IEnumerable<uint> ahora) { return ahora.Where(i => !vistasAntes.Contains(i)).ToList(); }

    public static string Recortar(string s, int max)
    {
        s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length <= max ? s : s.Substring(0, max - 1).TrimEnd() + "…";
    }

    static void Bucle()
    {
        UserNotificationListener l;
        try
        {
            l = UserNotificationListener.Current;
            var st = l.GetAccessStatus();
            if (st != UserNotificationListenerAccessStatus.Allowed) st = RT.Wait(l.RequestAccessAsync());
            if (st != UserNotificationListenerAccessStatus.Allowed) { Log.Write("Notificaciones: Windows no da acceso (" + st + ")"); hilo = null; return; }
        }
        catch (Exception e) { Log.Error("notificaciones: acceso", e); hilo = null; return; }
        bool primera = true;
        while (!parar)
        {
            try
            {
                var lista = RT.Wait(l.GetNotificationsAsync(NotificationKinds.Toast));
                var ids = lista.Select(n => n.Id).ToList();
                if (primera) { lock (vistas) vistas.UnionWith(ids); primera = false; }   // las que ya había no se muestran
                else
                {
                    List<uint> nuevas; lock (vistas) { nuevas = Nuevas(vistas, ids); vistas.UnionWith(nuevas); }
                    foreach (var n in lista.Where(x => nuevas.Contains(x.Id)))
                    {
                        var it = Leer(n);
                        if (it != null && Config.Notifications) Mostrar(it);
                    }
                }
            }
            catch (Exception e) { Log.Error("notificaciones: leer", e); Thread.Sleep(5000); }
            Thread.Sleep(1200);
        }
        hilo = null;
    }

    static NotifItem Leer(UserNotification n)
    {
        var it = new NotifItem { Id = n.Id };
        try { it.App = n.AppInfo.DisplayInfo.DisplayName ?? ""; } catch { }
        try { it.Aumid = n.AppInfo.AppUserModelId ?? ""; } catch { }
        try
        {
            var b = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
            if (b != null)
            {
                var t = b.GetTextElements().Select(x => x.Text ?? "").Where(x => x.Length > 0).ToList();
                if (t.Count > 0) it.Title = t[0];
                if (t.Count > 1) it.Body = string.Join(" · ", t.Skip(1).ToArray());
            }
        }
        catch { }
        if (it.Title.Length == 0 && it.Body.Length == 0) return null;
        return it;
    }

    static void Mostrar(NotifItem it)
    {
        try
        {
            var ui = Shell.Primary;
            if (ui == null || !ui.IsHandleCreated) return;
            ui.BeginInvoke(new Action(delegate
            {
                var p = new NotifPopup(it);
                abiertas.Insert(0, p);
                while (abiertas.Count > 4) abiertas[abiertas.Count - 1].Cerrar();
                Colocar();
                p.Mostrar();
            }));
        }
        catch { }
    }

    public static void Quitar(NotifPopup p) { abiertas.Remove(p); Colocar(); }

    // Apiladas bajo la barra, en la esquina superior derecha del monitor principal (la más nueva arriba).
    static void Colocar()
    {
        var a = Screen.PrimaryScreen.WorkingArea; float S = Shell.S;
        int y = Config.BarPosition == 1 ? a.Bottom - (int)(12 * S) : a.Y + (int)(12 * S);
        foreach (var p in abiertas)
        {
            int x = a.Right - p.Width - (int)(12 * S);
            if (Config.BarPosition == 1) { y -= p.Height; p.Location = new Point(x, y); y -= (int)(8 * S); }
            else { p.Location = new Point(x, y); y += p.Height + (int)(8 * S); }
        }
    }

    // Clic: abre la app que la mandó (no se puede activar la acción concreta de otra app).
    public static void Abrir(NotifItem it)
    {
        if (string.IsNullOrEmpty(it.Aumid)) return;
        try { Process.Start("explorer.exe", "shell:AppsFolder\\" + it.Aumid); } catch (Exception e) { Log.Error("abrir notificación", e); }
    }
}

class NotifPopup : Form
{
    readonly NotifItem it; readonly float S;
    readonly Font fApp, fTit, fBody;
    readonly System.Windows.Forms.Timer vida = new System.Windows.Forms.Timer();
    string tit, body; bool cerrada;

    public NotifPopup(NotifItem i)
    {
        it = i; S = Shell.S;
        fApp = Fonts.Make(8f); fTit = Fonts.Make(10f, FontStyle.Bold); fBody = Fonts.Make(9.5f);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
        BackColor = Theme.Surface; Cursor = Cursors.Hand;
        tit = Notifs.Recortar(it.Title, 60); body = Notifs.Recortar(it.Body, 180);
        int w = (int)(360 * S), pad = (int)(14 * S);
        int h = pad + (int)(16 * S) + (int)(20 * S);
        if (body.Length > 0) using (var g = CreateGraphics()) h += Math.Min((int)(60 * S), (int)g.MeasureString(body, fBody, w - pad * 2).Height) + (int)(2 * S);
        Size = new Size(w, h + pad);
        vida.Interval = Math.Max(2, Config.NotifSeconds) * 1000;
        vida.Tick += delegate { Cerrar(); };
        MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) Notifs.Abrir(it); Cerrar(); };
        MouseEnter += delegate { vida.Stop(); };
        MouseLeave += delegate { vida.Stop(); vida.Start(); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x08000000; return cp; } }   // sin barra de tareas ni foco
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Corners(Handle, Config.Corners == 1 ? 1 : 2); Native.Border(Handle, Native.ColorRef(Theme.Accent)); }

    public void Mostrar()
    {
        Opacity = 0.97; Show();
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        vida.Start();
    }

    public void Cerrar()
    {
        if (cerrada) return; cerrada = true;
        vida.Stop(); Notifs.Quitar(this);
        try { Close(); Dispose(); } catch { }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Theme.Surface);
        float pad = 14 * S, x = pad, y = pad, w = Width - pad * 2;
        using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, 0, 3 * S, Height);   // franja de acento, como el borde de mako
        UI.Str(g, Notifs.Recortar(it.App, 40), fApp, new RectangleF(x, y, w, 16 * S), Theme.Muted, StringAlignment.Near);
        y += 16 * S;
        UI.Str(g, tit, fTit, new RectangleF(x, y, w, 20 * S), Theme.Text, StringAlignment.Near);
        y += 20 * S;
        if (body.Length > 0)
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(body, fBody, b, new RectangleF(x, y + 2 * S, w, Height - y - pad));
    }
}
