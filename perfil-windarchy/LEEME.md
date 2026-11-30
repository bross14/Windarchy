# Perfil Windarchy para Mosaico

Este perfil deja Mosaico lo mas cerca posible de un escritorio Hyprland en Windows:
tema **Tokyo Night**, disposicion **dwindle** (Espiral), esquinas rectas, borde de 2 px,
huecos, cinco escritorios, cambio instantaneo, barra superior opaca y minimalista, y los
atajos de estilo Hyprland que Mosaico puede reproducir.

## 0. Instalacion

Lo mas sencillo es `instalar-todo.ps1` (ver `INSTALAR.md`). Este apartado queda como
referencia por si hay que reinstalar o reparar algo a mano.

Instalacion completa (desde la carpeta del repositorio):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

El instalador vuelve a poner el fondo generado por Mosaico. Si quieres conservar tu fondo
actual, despues de instalar:

```powershell
Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name WallPaper -Value "$env:USERPROFILE\Pictures\mi-fondo.png"
rundll32.exe user32.dll,UpdatePerUserSystemParameters
```

Reparacion minima (no toca fondo, modo oscuro, Snap ni iconos):

```powershell
$d = "$env:LOCALAPPDATA\Mosaico"
New-Item -ItemType Directory -Force $d | Out-Null
Copy-Item .\Mosaico.exe, .\restaurar.ps1, .\ajuste-ventanas.ps1 $d -Force
Stop-Process -Name Mosaico -Force -ErrorAction SilentlyContinue
Start-Process "$d\Mosaico.exe"
```

## 1. Aplica el perfil

```powershell
powershell -ExecutionPolicy Bypass -File .\perfil-windarchy\aplicar.ps1
```

Copia `ajustes.ini`, `atajos.ini` y `reglas.txt` a `%LOCALAPPDATA%\Mosaico` (guarda una
copia `.bak` de los anteriores) y recarga Mosaico.

## 2. Fuente

Windarchy usa **JetBrainsMono Nerd Font**. Mosaico busca la familia `JetBrains Mono`
(con espacio), asi que la Nerd Font no la detecta por nombre. Haz esto:

1. Descarga **JetBrains Mono** normal: <https://www.jetbrains.com/lp/mono/>
2. Copia los `.ttf` a `%LOCALAPPDATA%\Mosaico\fuentes`.
3. Reinicia Mosaico.

La Nerd Font (`JetBrainsMono NF`) ya esta instalada y la usa la terminal (ver seccion 3).

## 3. Terminal (ya configurada)

Instalado con winget: **Windows Terminal 1.25**, **PowerShell 7.7**, **Oh My Posh 33.2** y
la fuente **JetBrainsMono NF** (`oh-my-posh font install JetBrainsMono`).

Todo vive en `perfil-windarchy\terminal` y se reaplica con:

```powershell
powershell -ExecutionPolicy Bypass -File .\perfil-windarchy\terminal\aplicar-terminal.ps1
```

| Archivo | Destino | Que hace |
|---|---|---|
| `settings.json` | `%LOCALAPPDATA%\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState` | esquema Tokyo Night con la paleta exacta de Windarchy (`themes/tokyo-night/colors.toml`), JetBrainsMono NF 11, cursor de bloque, sin barra de desplazamiento, pestanas compactas y barra de titulos `#16161E` |
| `windarchy.omp.json` | `%USERPROFILE%\.config\oh-my-posh\` | prompt que replica `config/starship.toml` de Windarchy: carpeta y rama git en cian, `❯` en negrita y `✗` si falla el comando |
| `profile.ps1` | `Documents\PowerShell\profile.ps1` | carga Oh My Posh al abrir PowerShell 7 |

Notas:

- La paleta es literal de Windarchy, incluido su cian `#449dab` / `#0db9d7` (no usa el
  `#7dcfff` clasico de Tokyo Night). El unico cambio es la seleccion de texto (`#283457`)
  para que siga siendo legible.
- `pwsh.exe` es el perfil predeterminado. `Super + Intro` abre una ventana **nueva**, que
  Mosaico coloca en el mosaico.
- El script tambien deja Windows Terminal como terminal predeterminada del sistema
  (`HKCU:\Console\%%Startup`). Para revertir: Configuracion > Sistema > Para programadores >
  Terminal > "Dejar que Windows decida", o usa `-NoPredeterminada` y borra esa clave.
- Windarchy usa Alacritty con `decorations = "None"`; Windows Terminal no puede quitar su
  barra de titulo, asi que esa es la diferencia visual principal. Si prefieres Alacritty:
  `winget install Alacritty.Alacritty` y cambia `Launcher.TerminalPath()` (mejora 4).

Opcional, para un stack CLI de Linux: WSL2 + Arch/Ubuntu con zsh, tmux, Neovim/LazyVim,
btop, fastfetch, yazi y lazygit. La terminal se ve igual, pero el escritorio sigue siendo
Windows.

## 4. Fondo

Mosaico genera su propio fondo segun el tema. Si prefieres una imagen tuya (por ejemplo
un fondo Tokyo Night), guardala fuera de la carpeta de Mosaico
(en `Pictures`) y ponlo como fondo. Si lo guardas dentro de `%LOCALAPPDATA%\Mosaico` como
`fondo.png`, Mosaico lo considera suyo y puede regenerarlo al cambiar de tema.

## 5. Que cambia el perfil

| Ajuste | Hyprland (referencia) | Perfil |
|---|---|---|
| Tema | Tokyo Night | `tema=Tokyo Night` |
| Disposicion | dwindle | `disenos=4,...` (Espiral) |
| Huecos | 5 dentro / 10 fuera | `separacion=8` (Mosaico solo tiene uno) |
| Borde | 2 px | `grosor_borde=2` |
| Esquinas | rectas (rounding 0) | `esquinas=1` |
| Cambio de escritorio | instantaneo | `transicion=0` |
| Atenuar inactivas | no | `atenuar_inactivas=0` |
| Barra | arriba, opaca, minimalista | logo+escritorios / reloj / estado |
| Escritorios | 1-5 | `escritorios=5` |

Atajos principales del perfil:

| Atajo | Accion |
|---|---|
| `Alt izq + Espacio` | Lanzador / menu |
| `Super + Intro` | Terminal |
| `Super + Q` o `Super + W` | Cerrar ventana |
| `Super + F` | Pantalla completa |
| `Super + T` | Flotante |
| `Super + O` | Fijar |
| `Super + L` | Cambiar disposicion |
| `Super + K` | Hoja de atajos |
| `Super + Tab` / `Super + Mayus + Tab` | Escritorio siguiente / anterior |
| `Super + 1..5` | Ir al escritorio |
| `Super + Mayus + 1..5` | Mover ventana al escritorio |
| `Super + S` / `Super + Alt + S` | Cajon / enviar al cajon |
| `Super + Ctrl + A/B/N/P` | Audio / Bluetooth / Red / Energia |
| `Super + Ctrl + V` | Portapapeles |
| `Super + Ctrl + E` | Emojis |
| `Super + Ctrl + L` | Bloquear |
| `Super + Ctrl + T` | Siguiente tema |
| `Super + Ctrl + C` | Captura |
| `Super + Shift + F` | Archivos |

## 6. Lo que Windows no permite (y mejoras pendientes)

No se puede replicar al 100% porque Hyprland es un compositor Wayland:

- desenfoque real en ventanas de apps, bordes degradados y sombras de Hyprland;
- quitar la barra de titulo de todas las apps;
- escritorios independientes por monitor;
- bandeja del sistema dentro de la barra (Mosaico usa la de Windows);
- grupos de ventanas, consola quake, layout scrolling;
- notificaciones, bloqueo y OSD de Quickshell;
- portapapeles unificado a nivel de compositor.

Mejoras de codigo que acercarian mucho Mosaico (ya se pueden hacer):

1. **Huecos separados**: `separacion` interior 5 y exterior 10 (hoy es un solo valor).
2. **`Super + Shift + Espacio`**: mostrar/ocultar la barra, como Windarchy.
3. **`Super + Shift + Retroceso`**: quitar/poner huecos.
4. **Terminal configurable**: detectar Alacritty/Ghostty/WezTerm antes que Windows Terminal.
5. **Atajos `run:`**: permitir `Super+Shift+B = run:brave` en `atajos.ini` para abrir apps.
6. **Portapapeles unificado**: `Super + C/V/X/A` sintetizando Ctrl+C/V/X/A.
7. **Borde degradado** cian-verde como el de Windarchy.
8. **Bandeja del sistema** y **escritorios por monitor** (mas trabajo).
