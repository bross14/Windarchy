// Pruebas automáticas: Windarchy.exe --pruebas  (escribe pruebas.log y devuelve el número de fallos).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

static class Tests
{
    static int fails, total;
    static readonly List<string> log = new List<string>();

    static void Check(bool ok, string name)
    {
        total++;
        if (!ok) fails++;
        log.Add((ok ? "OK    " : "FALLO ") + name);
    }

    public static int Run()
    {
        // Mosaico: todos los diseños, de 1 a 9 ventanas
        var inner = new Rectangle(10, 50, 1900, 1000);
        for (int layout = 0; layout < Config.LayoutCount; layout++)
            for (int n = 1; n <= 9; n++)
            {
                var r = Tiler.Compute(n, inner, 10, layout, 0.55);
                bool ok = r.Count == n && r.All(x => x.Width > 0 && x.Height > 0 && inner.Contains(x));
                if (layout != 2)
                    for (int i = 0; i < r.Count && ok; i++) for (int j = i + 1; j < r.Count; j++) if (r[i].IntersectsWith(r[j])) { ok = false; break; }
                Check(ok, "diseño " + Config.LayoutNamesEs[layout] + " con " + n + " ventanas");
            }

        // Calculadora y unidades
        double v;
        Check(Calc.TryEval("2*35", out v) && v == 70, "calc 2*35");
        Check(Calc.TryEval("(10+5)/4", out v) && v == 3.75, "calc (10+5)/4");
        Check(Calc.TryEval("2^10", out v) && v == 1024, "calc 2^10");
        Check(Calc.TryEval("50%*200", out v) && v == 100, "calc 50%*200");
        Check(!Calc.TryEval("2*(3", out v), "calc rechaza paréntesis sin cerrar");
        string s;
        Check(Units.TryConvert("10 km a mi", out s) && s.Contains("6,2137"), "unidades km→mi: " + s);
        Check(Units.TryConvert("100 c a f", out s) && s.EndsWith("212 f"), "unidades °C→°F: " + s);
        Check(Units.TryConvert("1 gb en mb", out s) && s.Contains("1.024"), "unidades GB→MB: " + s);
        Check(!Units.TryConvert("10 km a kg", out s), "unidades incompatibles rechazadas");

        // Atajos
        Binding b;
        Check(KeyBinds.Parse("Super+Mayus+1", out b) && b.Win && b.Shift && !b.Alt && b.Vk == 0x31, "atajo Super+Mayus+1");
        Check(KeyBinds.Parse("Alt+Espacio", out b) && b.Alt && b.Vk == 32, "atajo Alt+Espacio");
        Check(KeyBinds.Parse("AltIzq+Espacio", out b) && b.Alt && b.AltLeft && !b.AltRight && b.Vk == 32, "atajo AltIzq+Espacio");
        Check(KeyBinds.Parse("AltDer+Espacio", out b) && b.Alt && b.AltRight && !b.AltLeft && b.Vk == 32, "atajo AltDer+Espacio");
        Check(KeyBinds.Parse("Super+Izquierda", out b) && b.Vk == 37, "atajo Super+Izquierda");
        Check(!KeyBinds.Parse("Super+Inventada", out b), "atajo inválido rechazado");
        Check(Actions.IndexOf("escritorio_9") >= 0 && Actions.IndexOf("mover_a_1") >= 0, "acciones de escritorio");

        // Reglas
        var fp = new List<string>(); var ft = new List<string>(); var ws = new List<KeyValuePair<int, string>>();
        Rules.Parse(new[] { "# comentario", "steam.exe", "titulo:Imagen con imagen", "2: brave", "4: titulo:WhatsApp" }, fp, ft, ws);
        Check(fp.SequenceEqual(new[] { "steam" }), "regla flotar por proceso");
        Check(ft.SequenceEqual(new[] { "imagen con imagen" }), "regla flotar por título");
        Check(ws.Count == 2 && ws[0].Key == 2 && ws[0].Value == "brave" && ws[1].Value == "titulo:whatsapp", "reglas de escritorio");

        // Búsqueda del lanzador
        Check(Launcher.Score("Brave", "brv") > 0, "búsqueda tolerante brv→Brave");
        Check(Launcher.Score("Brave", "br") > Launcher.Score("Cobra", "br"), "prioriza el inicio de palabra");
        Check(Launcher.Score("Brave", "xyz") < 0, "búsqueda descarta lo que no coincide");

        // QR
        Check(Qr.FormatBits(0) == 0x77C4, "QR bits de formato (L, máscara 0)");
        var m = Qr.Encode("WIFI:T:WPA;S:Prueba;P:clave1234;;");
        Check(m != null && m.GetLength(0) == 29, "QR versión 3 para una red Wi-Fi corta");
        Check(m != null && m[0, 0] && m[6, 6] && !m[7, 7] && m[2, 2], "QR patrón localizador");
        var rs = Qr.ReedSolomon(new byte[] { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17 }, 10);
        Check(rs.SequenceEqual(new byte[] { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 }), "QR Reed-Solomon (vector de referencia)");
        Check(Qr.Encode(new string('x', 400)) == null, "QR rechaza textos demasiado largos");

        // Temas y Wi-Fi
        bool themesOk = true;
        foreach (var t in Theme.All) try { Theme.Apply(t.Name, ""); } catch { themesOk = false; }
        Check(themesOk, "los " + Theme.All.Length + " temas se aplican");
        Theme.Apply(Config.ThemeName, Config.Accent);
        Check(WifiExtra.QrText("Mi;Red", "a:b", true) == @"WIFI:T:WPA;S:Mi\;Red;P:a\:b;;", "texto QR de Wi-Fi escapado");

        // Diario de sesión (fase 1 del modo sesión)
        var ents = new[]
        {
            new EntradaDiario { Hwnd = 123456, Pid = 42, Clase = "Chrome_WidgetWin_1", Mostrar = 3, X = -8, Y = 10, Ancho = 1920, Alto = 1040 },
            new EntradaDiario { Hwnd = 777, Pid = 9, Clase = "con\ttab", Mostrar = 0, X = 0, Y = 0, Ancho = 0, Alto = 0, Origen = 1 }
        };
        var txt = DiarioSesion.Serializar(3, 1, ents);
        int barra, iconos; List<EntradaDiario> leidas;
        Check(DiarioSesion.Analizar(txt, out barra, out iconos, out leidas) && barra == 3 && iconos == 1 && leidas.Count == 2, "diario: ida y vuelta");
        Check(leidas.Count == 2 && leidas[0].Hwnd == 123456 && leidas[0].Pid == 42 && leidas[0].Mostrar == 3 && leidas[0].X == -8 && leidas[0].Alto == 1040 && leidas[0].Origen == 0, "diario: campos de la ventana");
        Check(leidas.Count == 2 && leidas[1].Clase == "con tab" && leidas[1].Origen == 1, "diario: clase limpia y origen");
        var danado = new List<string>(txt) { "basura", "1\t2\t3", "x\t1\tC\t1\t0\t0\t10\t10" };
        Check(DiarioSesion.Analizar(danado, out barra, out iconos, out leidas) && leidas.Count == 2, "diario: líneas dañadas se saltan");
        Check(DiarioSesion.Analizar(new[] { "mosaico-sesion\t1\tbarra=2\tfecha", "5\t6\tC\t1\t0\t0\t10\t10" }, out barra, out iconos, out leidas)
              && barra == 2 && iconos == -1 && leidas.Count == 1 && leidas[0].Origen == 0, "diario: formato de la fase 1 sigue valiendo");
        Check(!DiarioSesion.Analizar(new[] { "otra cosa" }, out barra, out iconos, out leidas), "diario: cabecera ajena rechazada");
        Check(!DiarioSesion.Analizar(new string[0], out barra, out iconos, out leidas), "diario: archivo vacío rechazado");

        // Foto de escritorios (fuera y dentro de la sesión)
        var wsa = new Workspaces();
        var foto = new Workspaces.Foto { Current = 3, Counter = 10 };
        foto.Owner[new IntPtr(11)] = 3; foto.Owner[new IntPtr(22)] = 1; foto.Seq[new IntPtr(11)] = 5; foto.Hidden.Add(new IntPtr(22)); foto.Pinned.Add(new IntPtr(11));
        wsa.Importar(foto);
        var copia = wsa.Exportar(null);
        Check(copia.Current == 3 && copia.Owner.Count == 2 && copia.Owner[new IntPtr(11)] == 3 && copia.Hidden.Contains(new IntPtr(22)) && copia.Pinned.Contains(new IntPtr(11)), "sesión: foto de escritorios ida y vuelta");
        var filtrada = wsa.Exportar(h => h != new IntPtr(22));
        Check(filtrada.Owner.Count == 1 && !filtrada.Hidden.Contains(new IntPtr(22)), "sesión: foto filtrada sin las ventanas de fuera");
        wsa.Importar(new Workspaces.Foto());
        Check(wsa.All().Count == 0 && wsa.Current == 1, "sesión: escritorios vacíos al entrar por primera vez");
        Check(Actions.IndexOf("sesion") >= 0, "acción sesion registrada");

        // Guardián
        Check(Guardian.Decidir(true, 0, false) == Guardian.Paso.Salir, "guardián: sin diario termina");
        Check(Guardian.Decidir(false, 0, false) == Guardian.Paso.Salir, "guardián: Mosaico salió bien, termina sin tocar nada");
        Check(Guardian.Decidir(false, 0, true) == Guardian.Paso.Restaurar, "guardián: Mosaico muerto en sesión, restaura");
        Check(Guardian.Decidir(true, Guardian.LimiteColgado - 1, true) == Guardian.Paso.Seguir, "guardián: un cuelgue corto no restaura");
        Check(Guardian.Decidir(true, Guardian.LimiteColgado, true) == Guardian.Paso.Restaurar, "guardián: un cuelgue largo restaura");
        Check(Guardian.Decidir(true, 0, true) == Guardian.Paso.Seguir, "guardián: todo bien, sigue vigilando");

        // Apps portables del lanzador
        var pa = PortableApps.Parse(new[] { "# comentario", "Yazi | yazi\\yazi.exe | 1", "Alacritty | alacritty\\alacritty.exe | 0", "Neovim|neovim\\nvim.exe|1|--clean", "roto", "| x.exe | 1", "Abs | C:\\x\\y.exe" }, @"C:\apps");
        Check(pa.Count == 4, "apps: líneas válidas leídas (" + pa.Count + ")");
        Check(pa.Count == 4 && pa[0].Name == "Yazi" && pa[0].Exe == @"C:\apps\yazi\yazi.exe" && pa[0].Terminal, "apps: ruta relativa y terminal");
        Check(pa.Count == 4 && !pa[1].Terminal && pa[2].Args == "--clean" && pa[3].Exe == @"C:\x\y.exe", "apps: argumentos y ruta absoluta");
        string tf, ta;
        PortableApps.ForTerminal(pa[0], @"C:\apps\alacritty\alacritty.exe", out tf, out ta);
        Check(tf.EndsWith("alacritty.exe") && ta == "-e \"C:\\apps\\yazi\\yazi.exe\"", "apps: yazi dentro de Alacritty");
        PortableApps.ForTerminal(pa[2], @"C:\wt.exe", out tf, out ta);
        Check(tf == @"C:\wt.exe" && ta == "\"C:\\apps\\neovim\\nvim.exe\" --clean", "apps: Neovim dentro de Windows Terminal");
        PortableApps.ForTerminal(pa[0], "powershell.exe", out tf, out ta);
        Check(tf == @"C:\apps\yazi\yazi.exe", "apps: sin terminal conocida se abre sola");

        // Apps de la Tienda (shell:AppsFolder)
        Check(AppsTienda.EsAumid("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App") && AppsTienda.EsAumid("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"), "tienda: AUMID reconocidos");
        Check(!AppsTienda.EsAumid(@"C:\Program Files\x!y.exe") && !AppsTienda.EsAumid("{6D809377-6AF0-444B-8957-A3773F02200E}\\app.exe") && !AppsTienda.EsAumid("sin-exclamacion") && !AppsTienda.EsAumid("!x") && !AppsTienda.EsAumid("x!") && !AppsTienda.EsAumid(null), "tienda: rutas y textos raros rechazados");
        var tienda = AppsTienda.Load();
        Check(tienda.All(t => t.Key.Length > 0 && AppsTienda.EsAumid(t.Value)), "tienda: shell:AppsFolder leído (" + tienda.Count + " apps)");

        // Bandeja del sistema: mensajes de Shell_NotifyIcon
        Func<uint, uint, uint, uint, string, uint, byte[]> nim = (msg, flags, hwndv, uid, tip, ver) =>
        {
            var d = new byte[8 + 956];
            BitConverter.GetBytes(TrayHost.Signature).CopyTo(d, 0); BitConverter.GetBytes(msg).CopyTo(d, 4);
            BitConverter.GetBytes(956u).CopyTo(d, 8); BitConverter.GetBytes(hwndv).CopyTo(d, 12); BitConverter.GetBytes(uid).CopyTo(d, 16);
            BitConverter.GetBytes(flags).CopyTo(d, 20); BitConverter.GetBytes(0x8001u).CopyTo(d, 24);
            System.Text.Encoding.Unicode.GetBytes(tip).CopyTo(d, 32); BitConverter.GetBytes(ver).CopyTo(d, 8 + 800);
            return d;
        };
        var tmsg = TrayHost.Parse(nim(TrayHost.NIM_ADD, TrayHost.NIF_MESSAGE | TrayHost.NIF_TIP, 0x1234, 7, "Discord", 0));
        Check(tmsg != null && tmsg.HWnd == 0x1234 && tmsg.UID == 7 && tmsg.CallbackMessage == 0x8001 && tmsg.Tip == "Discord", "bandeja: lee NOTIFYICONDATA");
        Check(TrayHost.Parse(new byte[40]) == null, "bandeja: rechaza datos sin la firma");
        TrayHost.Icons.Clear();
        Check(TrayHost.Apply(tmsg) && TrayHost.Icons.Count == 1, "bandeja: NIM_ADD añade el icono");
        Check(TrayHost.Apply(TrayHost.Parse(nim(TrayHost.NIM_ADD, TrayHost.NIF_TIP, 0x1234, 7, "Discord 2", 0))) && TrayHost.Icons.Count == 1 && TrayHost.Icons[0].Tip == "Discord 2", "bandeja: NIM_ADD repetido actualiza");
        Check(TrayHost.Apply(TrayHost.Parse(nim(TrayHost.NIM_SETVERSION, 0, 0x1234, 7, "", 4))) && TrayHost.Icons[0].Version == 4, "bandeja: NIM_SETVERSION");
        Check(!TrayHost.Apply(TrayHost.Parse(nim(TrayHost.NIM_MODIFY, TrayHost.NIF_TIP, 0x9999, 1, "x", 0))), "bandeja: NIM_MODIFY de un icono desconocido falla");
        var ck = TrayHost.ClickMessages(TrayHost.Icons[0], false, false, new Point(100, 20));
        Check(ck.Count == 3 && ck[2].Value.ToInt32() == (0x7B | (7 << 16)) && ck[0].Key.ToInt32() == (100 | (20 << 16)), "bandeja: clic derecho versión 4 (WM_CONTEXTMENU)");
        TrayHost.Icons[0].Version = 0;
        ck = TrayHost.ClickMessages(TrayHost.Icons[0], true, false, new Point(1, 1));
        Check(ck.Count == 2 && ck[0].Key.ToInt32() == 7 && ck[0].Value.ToInt32() == 0x201 && ck[1].Value.ToInt32() == 0x202, "bandeja: clic izquierdo versión antigua");
        // Posición del icono (Shell_NotifyIconGetRect): responde Mosaico con el sitio donde lo dibuja
        TrayHost.SetRects(new List<TrayIcon> { TrayHost.Icons[0] }, new List<Rectangle> { new Rectangle(900, 4, 39, 50) });
        Func<int, byte[]> idq = which => { var d = new byte[40]; BitConverter.GetBytes(which).CopyTo(d, 4); BitConverter.GetBytes(0x1234u).CopyTo(d, 16); BitConverter.GetBytes(7u).CopyTo(d, 20); return d; };
        int rr;
        Check(TrayHost.IconRectAnswer(idq(1), out rr) && rr == TrayHost.MakeLong(900, 4), "bandeja: posición del icono, esquina superior izquierda");
        Check(TrayHost.IconRectAnswer(idq(2), out rr) && rr == TrayHost.MakeLong(939, 54), "bandeja: posición del icono, esquina inferior derecha");
        TrayHost.SetRects(new List<TrayIcon>(), new List<Rectangle>());
        Check(!TrayHost.IconRectAnswer(idq(1), out rr), "bandeja: icono sin dibujar, contesta explorer");
        Check(TrayHost.Apply(TrayHost.Parse(nim(TrayHost.NIM_DELETE, 0, 0x1234, 7, "", 0))) && TrayHost.Icons.Count == 0, "bandeja: NIM_DELETE quita el icono");
        // Mensaje de barra real capturado en Windows 11 26300 (ABM_GETTASKBARPOS, 64 bytes)
        var ab = new byte[64]; ab[0] = 0x28; ab[40] = 5; BitConverter.GetBytes(0xC0E9L).CopyTo(ab, 48); BitConverter.GetBytes(0x2548u).CopyTo(ab, 56);
        uint abm, abp; long abh;
        Check(TrayHost.AppBarFields(ab, out abm, out abh, out abp) && abm == 5 && abh == 0xC0E9 && abp == 0x2548, "bandeja: mensaje de barra de 64 bytes (Windows 11)");
        Check(!TrayHost.AppBarFields(new byte[40], out abm, out abh, out abp), "bandeja: mensaje de barra de tamaño desconocido se reenvía");
        Check(Config.AllModules.Contains("bandeja"), "bandeja: módulo disponible en la barra");

        // Gestos de 3 dedos
        Check(Gestos.Clasificar(-0.3, 0.02) == "izquierda" && Gestos.Clasificar(0.3, -0.05) == "derecha", "gestos: deslizar a izquierda y derecha");
        Check(Gestos.Clasificar(0.02, -0.3) == "arriba" && Gestos.Clasificar(-0.03, 0.25) == "abajo", "gestos: deslizar arriba y abajo");
        Check(Gestos.Clasificar(0.05, 0.04) == null, "gestos: movimiento corto no cuenta");
        Check(Gestos.Clasificar(0.25, 0.22) == null, "gestos: diagonal no cuenta");
        Check(Gestos.AccionPara("izquierda") == Config.GestureLeft || Actions.IndexOf(Config.GestureLeft) < 0, "gestos: acción configurada");
        Check(Actions.IndexOf("escritorio_siguiente") >= 0 && Actions.IndexOf("vista_general") >= 0 && Actions.IndexOf("cajon") >= 0, "gestos: acciones de serie válidas");

        // Notificaciones
        var vistasPrueba = new HashSet<uint> { 1, 2, 3 };
        Check(Notifs.Nuevas(vistasPrueba, new uint[] { 2, 3, 4, 5 }).SequenceEqual(new uint[] { 4, 5 }), "notificaciones: solo las nuevas");
        Check(Notifs.Nuevas(vistasPrueba, new uint[] { 1 }).Count == 0, "notificaciones: nada nuevo, nada que mostrar");
        Check(Notifs.Recortar("Hola\nmundo", 50) == "Hola mundo", "notificaciones: saltos de línea a espacios");
        Check(Notifs.Recortar(new string('a', 30), 10) == new string('a', 9) + "…", "notificaciones: texto largo recortado");

        // Carpeta de datos (instalación en Program Files)
        Check(Config.EnCarpeta(@"C:\Program Files\Mosaico", @"C:\Program Files"), "datos: exe en Program Files detectado");
        Check(!Config.EnCarpeta(@"C:\Program Files (x86)\Mosaico", @"C:\Program Files"), "datos: Program Files (x86) no se confunde con Program Files");
        Check(!Config.EnCarpeta(@"C:\Program FilesX\Mosaico", @"C:\Program Files"), "datos: carpeta con nombre parecido no cuenta");
        Check(Config.EnCarpeta(@"c:\program files\mosaico\", @"C:\Program Files\"), "datos: sin distinguir mayúsculas ni barra final");
        string pfDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mosaico");
        Check(Config.CarpetaDatos(pfDir) == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mosaico"), "datos: en Program Files se guardan en %LOCALAPPDATA%\\Mosaico");
        Check(Config.CarpetaDatos(@"C:\Users\x\proyecto") == @"C:\Users\x\proyecto", "datos: fuera de Program Files, junto al exe");

        // Restaurar en pantalla aunque el monitor ya no esté
        var mon = new[] { new Rectangle(0, 0, 1920, 1080) }; var prin = new Rectangle(0, 0, 1920, 1040);
        Check(DiarioSesion.AjustarAPantalla(new Rectangle(100, 100, 800, 600), mon, prin) == new Rectangle(100, 100, 800, 600), "pantalla: ventana visible no se mueve");
        Check(DiarioSesion.AjustarAPantalla(new Rectangle(2200, 100, 800, 600), mon, prin) == new Rectangle(560, 220, 800, 600), "pantalla: ventana de un monitor quitado se centra");
        Check(DiarioSesion.AjustarAPantalla(new Rectangle(1890, 100, 800, 600), mon, prin).X == 560, "pantalla: ventana casi fuera se recupera");
        Check(DiarioSesion.AjustarAPantalla(new Rectangle(3000, 0, 4000, 3000), mon, prin) == prin, "pantalla: ventana enorme se ajusta al monitor");
        Check(DiarioSesion.AjustarAPantalla(new Rectangle(-8, -8, 1936, 1056), mon, prin).X == -8, "pantalla: maximizada con borde negativo no se mueve");

        // Teclado en modo sesión (estricto)                                  win    alt    ctrl   shift  vk
        Check(KeyHook.Decidir(false, true, false, false, false, 0x58) == KeyHook.Regla.Pasar, "teclado: fuera de la sesión Win+X llega a Windows");
        Check(KeyHook.Decidir(true, true, false, false, false, 0x58) == KeyHook.Regla.Tragar, "teclado: en sesión Win+X no llega");
        Check(KeyHook.Decidir(true, true, false, false, false, 0x44) == KeyHook.Regla.Tragar, "teclado: en sesión Win+D no llega");
        Check(KeyHook.Decidir(true, true, false, false, false, 0x20) == KeyHook.Regla.Tragar, "teclado: en sesión Win+Espacio no llega");
        Check(KeyHook.Decidir(true, true, false, false, false, 0x4C) == KeyHook.Regla.Pasar, "teclado: Win+L siempre bloquea el equipo");
        Check(KeyHook.Decidir(true, false, false, true, true, 0x1B) == KeyHook.Regla.Pasar, "teclado: Ctrl+Mayús+Esc siempre abre el Administrador de tareas");
        Check(KeyHook.Decidir(true, false, false, true, false, 0x1B) == KeyHook.Regla.Tragar, "teclado: en sesión Ctrl+Esc no abre Inicio");
        Check(KeyHook.Decidir(true, false, true, false, false, 0x1B) == KeyHook.Regla.Tragar, "teclado: en sesión Alt+Esc no llega");
        Check(KeyHook.Decidir(true, false, true, false, false, 0x09) == KeyHook.Regla.Ventanas, "teclado: en sesión Alt+Tab abre el selector de Mosaico");
        Check(KeyHook.Decidir(true, false, true, false, false, 0x73) == KeyHook.Regla.Pasar, "teclado: Alt+F4 sigue cerrando la app");
        Check(KeyHook.Decidir(true, false, false, true, false, 0x43) == KeyHook.Regla.Pasar, "teclado: Ctrl+C llega a la app");
        Check(KeyHook.Decidir(false, false, true, true, true, 0x7B) == KeyHook.Regla.Panico, "teclado: Ctrl+Alt+Mayús+F12 es el pánico, dentro o fuera");
        Check(KeyHook.Decidir(true, false, true, true, true, 0x7B) == KeyHook.Regla.Panico, "teclado: el pánico gana al modo estricto");
        Check(!DiarioSesion.EsLaMisma(new IntPtr(1), ents[0]), "diario: no toca ventanas que ya no existen");
        Check(DiarioSesion.Existe || DiarioSesion.Restaurar() == -1, "restaurar sin diario no hace nada");
        Check(Config.ExpandirRuta("%LOCALAPPDATA%\\x.exe").StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)), "terminal: variables de entorno en la ruta");

        log.Insert(0,"Pruebas de Mosaico " + DateTime.Now + " — " + (total - fails) + "/" + total + " correctas");
        try { File.WriteAllLines(Path.Combine(Config.Dir, "pruebas.log"), log.ToArray()); } catch { }
        return fails;
    }
}
