# Windarchy

This project is for Windows users who want to try the Omarchy experience without installing it.
It is a graphical environment, so it does not harm the system in any way.

Windarchy = **Mosaico** (the tiling engine below) + the **Windarchy profile** (Tokyo Night, spiral layout, Hyprland-style
shortcuts and open-source terminal apps). Easy install: download `Windarchy-YYYYMMDD.zip` from [Releases](https://github.com/bross14/Windarchy/releases/latest),
extract it and double-click `Instalar Windarchy.cmd` (or run `powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1`).
Screenshots and the full command list are in the Spanish [README.md](README.md).

**Permissions:** everything is installed for your user only, without admin rights, except one optional UAC prompt
(step 8, accessibility/UIAccess: a local code-signing certificate and a copy in `C:\Program Files\Mosaico`; skip it with
`-SinUIAccess`). By hand, afterwards: turn on *Do not disturb* and set touchpad three-finger swipes to *Nothing* (the
installer opens both pages), and enable Location if you want the Wi‑Fi menu to list networks. The scripts never change
your system's PowerShell execution policy. Details: [README.md#permisos](README.md#permisos).

## Mosaico

A minimalist tiling desktop environment for Windows 11, inspired by Hyprland-style Linux setups.
It is an independent project, not affiliated with Omarchy, Hyprland or Microsoft. Licensed under [MIT](LICENSE).
The interface is available in Spanish and English: *Settings → General → Language*.

## Highlights

- **Tiling** with 7 layouts (master/stack, columns, monocle, grid, spiral, centered, rows), chosen per desktop.
- **Animations** when windows are re-tiled.
- **Mouse support**: resize to change the split, or drop one window on another to swap them.
- **Windows**: a colored active border, optional dimming of inactive windows, plus floating, fullscreen and pinned windows.
- **1–9 desktops** with names, transitions, app rules (float / open on desktop N), a scratchpad, a live-thumbnail overview, and state kept across restarts.
- **Bar** with configurable modules, top or bottom, floating, auto-hide, transparency, and one bar per monitor.
  - Bar modules: now playing, CPU/RAM graphs, disk, network speed, Wi-Fi, Bluetooth, keyboard layout, battery, volume, quick panel, power.
- **Own menus**:
  - **Wi-Fi**: connect, view the password, share as a QR code, forget networks.
  - **Volume**: output device, per-app volume, brightness, media controls.
  - **Battery**: power mode.
  - **Calendar**: notes for each day.
  - **Bluetooth**.
  - **Quick panel**.
  - **Tabbed settings**.
- **Launcher**: press the Windows key on its own to open it.
  - Fuzzy search, with your most-used apps first.
  - Calculator, unit converter, Windows settings pages and custom commands.
  - Modes: `/` files, `,` windows, `:` emoji, `@` clipboard history, `?` web search.
  - Ctrl+Shift+Enter runs the selection as administrator.
- **10 themes** (Mosaico, Tokyo Night, Catppuccin, Gruvbox, Nord, Everforest, Rosé Pine, Kanagawa, Mosaico Light, Latte), plus an accent color.
- **Wallpapers**: 5 generated styles, optionally one per desktop and on the lock screen.
- **On-screen indicators** for volume, brightness, desktop and layout.
- **Configuration**: rebind every shortcut in `atajos.ini`, edits apply live, and you can export or import your config.
- **Error log** in `registro.log` and 170 automated tests.

## Install / uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Mosaico\restaurar.ps1"
```

No admin rights are needed. Mosaico is compiled on your machine with the C# compiler that ships with Windows.
Your previous Windows settings are saved in `respaldo.json` and restored by `restaurar.ps1`.

## Main shortcuts (Super = Windows key)

| Shortcut | Action |
|---|---|
| Super | Launcher (the Start menu stays on Ctrl+Esc) |
| Super+Enter | Terminal |
| Super+Q | Close window |
| Super+V / F / P | Float · fullscreen · pin |
| Super+arrows (or H J K) | Move focus |
| Super+Shift+arrows | Swap windows |
| Super++ / Super+- | Grow / shrink the master window |
| Super+Shift+Space | Next layout |
| Super+1…9 / Super+Shift+1…9 | Go to a desktop / move the window to it |
| Super+Tab | Overview |
| Super+S / Super+Alt+S | Toggle the scratchpad / send a window to it |
| Super+A · C · W | Quick panel · calendar · Wi-Fi |
| Super+, | Settings |
| Super+F1 | All shortcuts |

## Config files (`%LOCALAPPDATA%\Mosaico`)

| File | Purpose |
|---|---|
| `ajustes.ini` | Settings |
| `atajos.ini` | Shortcuts (`combo = action`) |
| `reglas.txt` | App rules |
| `comandos.txt` | Launcher commands |
| `notas.txt` | Calendar notes |
| `registro.log` | Error log |

## Known limitations

Windows does not allow an app like Mosaico to:
- read the notification history (it is limited to Store apps);
- read calendar events without connecting an account;
- control do-not-disturb or night light (they have no public API);
- list Wi-Fi networks unless location services are turned on.

## Support

If Windarchy is useful to you and you want to support the project, you can donate via
[Mercado Pago](https://link.mercadopago.com.ar/brossdj) (also from the **Sponsor** button at the top). Thanks!
