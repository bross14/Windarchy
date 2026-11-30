# Instalar Windarchy en un Windows limpio

Instalas Windows y, encima, este entorno con un solo script.

## Qué necesitas

- Windows 11 (también funciona en Windows 10 reciente).
- Conexión a internet: descarga fuentes y apps desde GitHub y comprueba su SHA256.
- Una cuenta del grupo Administradores, solo para el paso del permiso de accesibilidad (un aviso de UAC).
  Sin ella, instala con `-SinUIAccess`.

Qué permisos se piden y qué hace cada script por su cuenta: ver [Permisos en el README](README.md#permisos).

## Pasos

1. Descarga `Windarchy-AAAAMMDD.zip` desde [Releases](https://github.com/bross14/Windarchy/releases/latest)
   y descomprímelo, por ejemplo en `Documentos` (o clona el repositorio con `git clone`).
2. Entra en la carpeta `Windarchy` y haz **doble clic en `Instalar Windarchy.cmd`**.
   Es lo mismo que abrir PowerShell en esa carpeta y ejecutar:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1
   ```

3. Acepta el aviso de UAC cuando salga (paso 8).
4. Al final se abren dos páginas de Configuración, para los dos ajustes que Windows no deja hacer desde un script:
   - **Notificaciones → No molestar: activado.** Mosaico muestra las notificaciones con su estilo.
   - **Panel táctil → Gestos de tres dedos → Deslizar: Nada.** Los gestos de 3 dedos los hace Mosaico.
5. Cierra sesión y vuelve a entrar (o reinicia): arrancarás directamente en Mosaico.

Para ver qué haría sin cambiar nada: `Windarchy.ps1 -Prueba`.

Opciones: `-SinApps`, `-SinFuentes`, `-SinWinget`, `-SinUIAccess`, `-SinSesion` (no arrancar en el modo sesión).

## Qué instala

| Paso | Qué |
|---|---|
| 2 | Compila `Windarchy.exe` con el compilador de C# de Windows y pasa sus pruebas |
| 3 | Mosaico en `%LOCALAPPDATA%\Mosaico`, arranque automático, fondo, modo oscuro, sin Snap ni iconos |
| 4 | JetBrains Mono (barra) y JetBrainsMono Nerd Font (terminal), solo para tu usuario |
| 5 | Perfil Windarchy: Tokyo Night, Espiral, 5 escritorios, barra con bandeja, atajos, arranque en modo sesión |
| 6 | Alacritty, yazi, Neovim, btop y mpv portables, con Tokyo Night y en el lanzador |
| 7 | PowerShell 7 y Oh My Posh con winget, y el prompt de Windarchy |
| 8 | Permiso de accesibilidad: atajos y mosaico también con ventanas de administrador |

## Uso básico

| Atajo | Acción |
|---|---|
| `Super+Mayús+Intro` | Entrar / salir del modo sesión |
| `Super` o `Super+Espacio` | Lanzador |
| `Super+Intro` | Terminal (Alacritty) |
| `Super+K` | Todos los atajos |
| `Ctrl+Alt+Mayús+F12` | Pánico: vuelve a Windows al instante |
| 3 dedos ← / → | Escritorio siguiente / anterior |
| 3 dedos ↑ / ↓ | Vista general / cajón |

## Deshacer

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar-uiaccess.ps1 -Quitar
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Mosaico\restaurar.ps1"
```
