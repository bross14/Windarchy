# Windarchy

Este proyecto es para usuarios de Windows que quieren conocer la experiencia de Omarchy sin tener que instalarlo.
Es un entorno gráfico, por lo cual no perjudica en nada al sistema.

**Windarchy** convierte Windows 11 en un escritorio en mosaico, minimalista y manejado con el teclado, al estilo de
los escritorios Hyprland de Linux. El motor es **Mosaico**: un único `Windarchy.exe` escrito en C# que se compila en tu propio
equipo con el compilador que ya trae Windows. No necesita .NET extra, ni Visual Studio, ni dependencias.

Encima va el **perfil Windarchy**: tema Tokyo Night, diseño espiral, 5 escritorios, barra superior, atajos al estilo
Hyprland y un juego de apps de terminal de código abierto (Alacritty, yazi, Neovim, btop, mpv).

> Proyecto independiente: no está afiliado a Omarchy, Hyprland ni Microsoft.
> Licencia [MIT](LICENSE).
> *English: see [README.en.md](README.en.md).*

![Mosaico con tres ventanas en diseño espiral](docs/capturas/01-mosaico.png)

---

## Índice

- [Cómo funciona](#cómo-funciona)
- [Capturas](#capturas)
- [Instalación rápida](#instalación-rápida)
- [Permisos](#permisos)
- [Comandos](#comandos)
- [Programas complementarios que se instalan](#programas-complementarios-que-se-instalan)
- [Atajos principales](#atajos-principales)
- [Configuración](#configuración)
- [Desinstalar](#desinstalar)
- [Limitaciones](#limitaciones)
- [Estructura del código](#estructura-del-código)
- [Colaborar](#colaborar)

---

## Cómo funciona

| Pieza | Qué hace |
|---|---|
| **Windarchy.exe** | Coloca las ventanas en mosaico, dibuja la barra superior, el lanzador, los menús y las notificaciones. Capta los atajos con la tecla Windows (Super). |
| **Escritorios propios** | Mosaico gestiona de 1 a 9 escritorios: oculta y muestra las ventanas de cada uno, sin usar los escritorios virtuales de Windows. |
| **Barra** | Sustituye a la barra de tareas: escritorios, reloj, bandeja del sistema, Bluetooth, Wi‑Fi, batería, volumen y energía. |
| **Modo sesión** | Opcional. Al iniciar sesión entras directo en Mosaico, como en un gestor de ventanas de Linux. `Ctrl+Alt+Mayús+F12` vuelve a Windows al instante. |
| **Perfil Windarchy** | Archivos `ajustes.ini`, `atajos.ini` y `reglas.txt` listos, más la configuración de terminal y apps con la paleta Tokyo Night. |
| **UIAccess (opcional)** | Una copia firmada localmente en `C:\Program Files\Mosaico` para que los atajos y el mosaico funcionen también con ventanas de administrador. |

Todo se instala para tu usuario (`%LOCALAPPDATA%\Mosaico`). Solo el paso de UIAccess pide permiso de administrador una vez.

---

## Capturas

### Mosaico y diseños

Las ventanas se reparten solas. Hay 7 diseños (principal + pila, columnas, monóculo, rejilla, espiral, centrado y filas)
y se elige uno por escritorio con `Super + L` (perfil Windarchy).

| Espiral (dwindle) | Otro diseño: centrado |
|---|---|
| ![Espiral](docs/capturas/01-mosaico.png) | ![Centrado](docs/capturas/02-diseno.png) |

### Vista general

`Super + Ctrl + Tab` muestra todos los escritorios con miniaturas en vivo.

![Vista general](docs/capturas/03-vista-general.png)

### Lanzador

Se abre con la tecla **Super** sola. Busca apps tolerando errores, pone primero las más usadas y tiene modos:
`/` archivos · `,` ventanas abiertas · `:` emojis · `@` portapapeles · `?` web. También hace de calculadora y conversor.

![Lanzador](docs/capturas/04-lanzador.png)

### Menús de la barra

| Panel rápido (`Super + Esc`) | Calendario con notas (`Super + Ctrl + Alt + D`) |
|---|---|
| ![Panel rápido](docs/capturas/05-panel-rapido.png) | ![Calendario](docs/capturas/06-calendario.png) |

| Volumen, brillo y música (`Super + Ctrl + A`) | Batería y modo de energía (`Super + Ctrl + P`) |
|---|---|
| ![Volumen](docs/capturas/07-volumen.png) | ![Batería](docs/capturas/08-bateria.png) |

### Ajustes y hoja de atajos

| Ajustes (`Super + ,`) | Todos los atajos (`Super + K`) |
|---|---|
| ![Ajustes](docs/capturas/09-ajustes.png) | ![Atajos](docs/capturas/10-atajos.png) |

---

## Instalación rápida

Requisitos: Windows 11 (o Windows 10 reciente) e internet para descargar fuentes y apps.

**La forma fácil (sin comandos):**

1. Descarga `Windarchy-AAAAMMDD.zip` desde [Releases](https://github.com/bross14/Windarchy/releases/latest).
2. Descomprímelo (clic derecho → *Extraer todo*).
3. Entra en la carpeta `Windarchy` y haz **doble clic en `Instalar Windarchy.cmd`**.

**Con Git y PowerShell:**

```powershell
git clone https://github.com/bross14/Windarchy.git
cd Windarchy
powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1
```

En los dos casos: acepta el aviso de UAC del paso 8, cierra sesión y vuelve a entrar. Los detalles paso a paso están en
[INSTALAR.md](INSTALAR.md).

Si solo quieres Mosaico, sin el perfil ni las apps:

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

---

## Permisos

Casi todo se instala **solo para tu usuario** y sin permisos de administrador. Esto es lo que hacen los scripts
por su cuenta y lo poco que tienes que aceptar o hacer tú.

**Lo que tienes que aceptar o hacer tú**

| Cuándo | Qué | ¿Obligatorio? |
|---|---|---|
| Al abrir `Instalar Windarchy.cmd` | Si Windows avisa de que el archivo viene de Internet, pulsa **Ejecutar** (o *Más información → Ejecutar de todas formas*). | Sí |
| Paso 7 del instalador | Si `winget` no puede instalar PowerShell 7 u Oh My Posh solo para tu usuario, Windows puede pedir **UAC** para instalarlos para todo el equipo. | No (`-SinWinget`) |
| Paso 8 del instalador | **Un aviso de UAC** (administrador) para el permiso de accesibilidad: así los atajos y el mosaico funcionan también con ventanas abiertas como administrador. | No (`-SinUIAccess`) |
| Al terminar | En **Configuración → Sistema → Notificaciones**, activa **No molestar**: Windarchy muestra las notificaciones con su estilo. El instalador abre esa página. | Recomendado |
| Al terminar | En **Configuración → Bluetooth y dispositivos → Panel táctil → Gestos de tres dedos**, pon **Deslizar: Nada**: los gestos de 3 dedos los hace Windarchy. El instalador abre esa página. | Solo con panel táctil |
| Cuando quieras | **Configuración → Privacidad y seguridad → Ubicación** activada: Windows la exige para que el menú Wi‑Fi pueda listar las redes. | Solo para el menú Wi‑Fi |

**Lo que hacen los scripts automáticamente (sin pedir nada)**

- Ejecutan los scripts con `-ExecutionPolicy Bypass` solo para esta instalación: **no cambian** la directiva de ejecución de tu sistema.
- Desbloquean los archivos del ZIP descargado (`Unblock-File`).
- Compilan `Windarchy.exe` con el compilador de C# que ya trae Windows.
- Copian el programa a `%LOCALAPPDATA%\Mosaico` y lo arrancan al iniciar sesión (entrada en `HKCU\...\Run` y una tarea programada de tu usuario).
- Instalan las fuentes para tu usuario y añaden las apps portables a tu `PATH` de usuario.
- Cambian ajustes de tu usuario (`HKCU`): fondo, modo oscuro, sin transparencias, sin Ajuste de ventanas de Windows 11, escritorio sin iconos y Windows Terminal como terminal predeterminada. Antes guardan tus valores en `respaldo.json`.

**Qué hace exactamente el paso con UAC (paso 8)**

1. Crea un certificado propio, **solo para firmar código** (no es una autoridad: no puede emitir certificados de webs), y firma `Windarchy.exe`. La clave privada no se puede exportar.
2. Añade la parte pública de ese certificado a *Entidades de certificación raíz de confianza* y *Editores de confianza* del equipo: Windows exige una firma de confianza para el permiso de accesibilidad.
3. Copia `Windarchy.exe` a `C:\Program Files\Mosaico` (Windows exige esa carpeta) y lo arranca **sin** privilegios de administrador.

Todo se deshace con `instalar-uiaccess.ps1 -Quitar` (quita el certificado y la carpeta) y `restaurar.ps1` (devuelve tus ajustes).

---

## Comandos

### Compilar y pasar las pruebas

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1          # genera Windarchy.exe
Start-Process .\Windarchy.exe --pruebas -Wait                    # 170 pruebas; resultado en pruebas.log
```

![Compilar y pruebas](docs/capturas/11-compilar.png)

### Ver qué haría el instalador sin cambiar nada

```powershell
powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1 -Prueba
```

![Windarchy.ps1 -Prueba](docs/capturas/12-instalar-windarchy.png)

### Todos los scripts

| Comando | Qué hace |
|---|---|
| `.\build.ps1` | Compila `Windarchy.exe` con `csc.exe` de .NET Framework 4 (viene con Windows) |
| `.\build.ps1 -UIAccess` | Compila la versión con permiso de accesibilidad y la firma con un certificado local |
| `Instalar Windarchy.cmd` | Doble clic: lanza `Windarchy.ps1` sin tener que abrir PowerShell |
| `.\Windarchy.ps1` | Instalación completa: Mosaico + fuentes + perfil Windarchy + apps + terminal + UIAccess |
| `.\Windarchy.ps1 -Prueba` | Muestra los pasos sin cambiar nada |
| `.\Windarchy.ps1 -SinApps -SinFuentes -SinWinget -SinUIAccess -SinSesion` | Omite partes de la instalación |
| `.\instalar.ps1` | Solo Mosaico en `%LOCALAPPDATA%\Mosaico` (opciones `-MantenerIconos`, `-MantenerAjuste`, `-ReiniciarExplorador`) |
| `.\instalar-uiaccess.ps1` / `-Quitar` | Instala o quita la copia con UIAccess en `C:\Program Files\Mosaico` |
| `.\perfil-windarchy\aplicar.ps1` | Aplica el perfil Windarchy a una instalación existente |
| `.\perfil-windarchy\apps\instalar-apps.ps1` | Descarga e instala las apps portables (`-Actualizar` para forzar) |
| `.\perfil-windarchy\terminal\aplicar-terminal.ps1` | Configura Windows Terminal, Oh My Posh y el perfil de PowerShell |
| `.\ajuste-ventanas.ps1` | Desactiva (o `-Activar`) el Ajuste de ventanas de Windows 11 |
| `.\restaurar.ps1` | Deshace todo y deja Windows como estaba |
| `.\empaquetar.ps1` | Genera `dist\Windarchy-AAAAMMDD.zip` (el que se publica en Releases) |
| `Windarchy.exe --accion <acción>` | Ejecuta una acción desde fuera, p. ej. `--accion vista_general` |
| `Windarchy.exe --restaurar` | Devuelve todas las ventanas a la normalidad |

---

## Programas complementarios que se instalan

`Windarchy.ps1` descarga cada programa desde el **repositorio oficial del proyecto en GitHub** (última versión) y
comprueba su **SHA256** antes de instalarlo. Todo va a tu usuario, sin administrador.

| Programa | Para qué | Origen | Dónde queda |
|---|---|---|---|
| [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono) | Fuente de la barra y los menús | GitHub releases | `%LOCALAPPDATA%\Mosaico\fuentes` |
| [JetBrainsMono Nerd Font](https://github.com/ryanoasis/nerd-fonts) | Fuente con iconos para la terminal | GitHub releases | Fuentes del usuario |
| [Alacritty](https://github.com/alacritty/alacritty) | Terminal (`Super + Intro`) | GitHub releases (portable) | `%LOCALAPPDATA%\Mosaico\apps\alacritty` |
| [yazi](https://github.com/sxyazi/yazi) | Explorador de archivos en terminal | GitHub releases | `...\apps\yazi` |
| [Neovim](https://github.com/neovim/neovim) | Editor | GitHub releases | `...\apps\neovim` |
| [btop4win](https://github.com/aristocratos/btop4win) | Monitor del sistema | GitHub releases | `...\apps\btop` |
| [mpv](https://github.com/shinchiro/mpv-winbuild-cmake) | Reproductor de vídeo | GitHub releases | `...\apps\mpv` |
| [PowerShell 7](https://github.com/PowerShell/PowerShell) | Shell de la terminal | `winget install Microsoft.PowerShell` | Programas |
| [Oh My Posh](https://ohmyposh.dev) | Prompt al estilo Windarchy | `winget install JanDeDobbeleer.OhMyPosh` | Programas |

Las apps aparecen en el lanzador y quedan configuradas con Tokyo Night (`perfil-windarchy\apps`). Si ya tenías una
configuración, se guarda una copia `.bak`; la de Neovim nunca se sobrescribe.

---

## Atajos principales

Super = tecla Windows. Estos son los del perfil Windarchy; todos se pueden cambiar en `atajos.ini`.

| Atajo | Acción |
|---|---|
| `Super` o `Alt + Espacio` | Lanzador |
| `Super + Intro` | Terminal |
| `Super + Q` / `Super + W` | Cerrar ventana |
| `Super + F` · `Super + T` · `Super + O` | Pantalla completa · flotante · fijar |
| `Super + ← ↓ ↑ →` | Mover el foco |
| `Super + Mayús + flechas` | Intercambiar ventanas |
| `Super + L` | Cambiar diseño |
| `Super + 1…5` / `Super + Mayús + 1…5` | Ir a un escritorio / mover la ventana a él |
| `Super + Tab` / `Super + Mayús + Tab` | Escritorio siguiente / anterior |
| `Super + Ctrl + Tab` | Vista general |
| `Super + Esc` · `Super + ,` | Panel rápido · ajustes |
| `Super + S` / `Super + Alt + S` | Cajón (scratchpad) / enviar al cajón |
| `Super + Ctrl + A / B / N / P` | Audio / Bluetooth / Red / Energía |
| `Super + Ctrl + V` · `Super + Ctrl + E` | Portapapeles · emojis |
| `Super + K` | Hoja de atajos |
| `Super + Mayús + Intro` | Entrar / salir del modo sesión |
| `Ctrl + Alt + Mayús + F12` | Pánico: vuelve a Windows al instante |
| 3 dedos ← → ↑ ↓ | Escritorio siguiente / anterior · vista general · cajón |

`Super + L` de Windows (bloquear) pasa a `Super + Ctrl + L`. `Ctrl + Alt + Supr` y `Ctrl + Mayús + Esc` nunca se bloquean.

---

## Configuración

Los archivos están en `%LOCALAPPDATA%\Mosaico` y los cambios se aplican al guardar.

| Archivo | Para qué sirve |
|---|---|
| `ajustes.ini` | Tema, diseño por escritorio, barra, módulos, nombres de escritorios, terminal, modo sesión… |
| `atajos.ini` | `combinación = acción` |
| `reglas.txt` | `proceso` o `titulo:texto` flotan; `3: proceso` se abre en el escritorio 3 |
| `comandos.txt` | Comandos propios del lanzador: `nombre = comando` |
| `registro.log` | Errores, para diagnosticar |

10 temas incluidos: Mosaico, Tokyo Night, Catppuccin, Gruvbox, Nord, Everforest, Rosé Pine, Kanagawa, Mosaico claro y Latte.
Más detalles del perfil en [perfil-windarchy/LEEME.md](perfil-windarchy/LEEME.md).

---

## Desinstalar

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar-uiaccess.ps1 -Quitar
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Mosaico\restaurar.ps1"
```

`restaurar.ps1` recupera tus ajustes de Windows desde `respaldo.json` (fondo, modo oscuro, Ajuste de ventanas, iconos).

---

## Limitaciones

Windows no deja que un programa como Mosaico:
- leer el historial de notificaciones (solo apps de la Tienda) ni tus calendarios sin conectar una cuenta;
- activar "No molestar" ni los gestos del panel táctil por script: el instalador abre esas páginas de Configuración;
- quitar la barra de título a todas las apps o tener desenfoque real como un compositor Wayland.

Sin el paso de UIAccess, las ventanas abiertas como administrador no se pueden mover ni reciben los atajos.

---

## Estructura del código

| Archivo | Contenido |
|---|---|
| `Mosaico.cs` | Núcleo: temas, Win32, idioma, registro, atajos (KeyHook) y arranque |
| `Barra.cs` / `Bandeja.cs` | Shell, barra y bandeja del sistema |
| `Ventanas.cs` | Escritorios, mosaico, borde y atenuación |
| `Sesion.cs` / `Guardian.cs` | Modo sesión y vuelta segura a Windows |
| `Lanzador.cs` | Lanzador |
| `Menus.cs` / `Paneles.cs` | Menús, panel rápido, ajustes, indicadores y vista general |
| `Notificaciones.cs` / `Gestos.cs` | Notificaciones propias y gestos de 3 dedos |
| `Sistema.cs` / `Sistema2.cs` / `WinRT.cs` | Wi‑Fi, audio, radios, Bluetooth y música |
| `Ajustes.cs` | Configuración, reglas, fondos y utilidades |
| `QR.cs` / `Iconos.cs` / `Pruebas.cs` | Códigos QR, iconos y 170 pruebas automáticas |
| `perfil-windarchy/` | Perfil Windarchy: ajustes, atajos, reglas, terminal y apps |

---

## Colaborar

Si Windarchy te sirve y querés apoyar el proyecto, podés hacer una donación por
[Mercado Pago](https://link.mercadopago.com.ar/brossdj) (también desde el botón
**Sponsor** de arriba). ¡Gracias!
