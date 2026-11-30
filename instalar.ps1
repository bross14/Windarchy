<#
.SYNOPSIS
  Instala Mosaico y deja Windows con un aspecto minimalista en mosaico (estilo Windarchy).

.DESCRIPTION
  - Compila Windarchy.exe si no existe (con el compilador de C# que trae Windows).
  - Lo instala en %LOCALAPPDATA%\Mosaico y lo deja arrancando al iniciar sesión.
  - Cambios estéticos: fondo minimalista en el color del tema, modo oscuro, sin transparencias,
    sin "Ajuste de ventanas" de Windows 11 y escritorio sin iconos.
  - Antes de tocar nada guarda tus valores en respaldo.json; restaurar.ps1 los devuelve.
  Todo es para el usuario actual: no necesita permisos de administrador.

.PARAMETER MantenerIconos
  No oculta los iconos del escritorio.

.PARAMETER MantenerAjuste
  No desactiva el "Ajuste de ventanas" de Windows 11.

.PARAMETER ReiniciarExplorador
  Reinicia el Explorador al final para que todos los cambios se vean al instante (cierra las carpetas abiertas).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\instalar.ps1
#>
param(
    [switch]$MantenerIconos,
    [switch]$MantenerAjuste,
    [switch]$ReiniciarExplorador
)
$ErrorActionPreference = 'Stop'
$src  = $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Mosaico'
New-Item -ItemType Directory -Force -Path $dest | Out-Null

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public class MosaicoWin {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  // Muestra u oculta los iconos del escritorio al momento (equivale a Ver > Mostrar iconos del escritorio).
  public static void DesktopIcons(bool show) {
    IntPtr view = FindWindowEx(FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
    IntPtr w = IntPtr.Zero;
    while (view == IntPtr.Zero && (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
      view = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
    if (view == IntPtr.Zero) return;
    IntPtr list = FindWindowEx(view, IntPtr.Zero, "SysListView32", "FolderView");
    if (list != IntPtr.Zero && IsWindowVisible(list) != show) PostMessage(view, 0x111, (IntPtr)0x7402, IntPtr.Zero);
  }
}
'@
[MosaicoWin]::SetProcessDPIAware() | Out-Null

# 1. Compilar si hace falta
if (-not (Test-Path (Join-Path $src 'Windarchy.exe'))) {
    "Compilando Mosaico..."
    & (Join-Path $src 'build.ps1')
    if (-not (Test-Path (Join-Path $src 'Windarchy.exe'))) { throw "No se pudo compilar Windarchy.exe" }
}

# 2. Cerrar una instancia en marcha (Windarchy.exe, o Mosaico.exe de versiones anteriores)
foreach ($viejo in @((Join-Path $dest 'Windarchy.exe'), (Join-Path $dest 'Mosaico.exe'))) {
    if ((Test-Path $viejo) -and (Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue)) { Start-Process $viejo -ArgumentList '--salir' -Wait }
}
for ($i = 0; $i -lt 10 -and (Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }

# 3. Copiar archivos (y quitar el Mosaico.exe de versiones anteriores)
Copy-Item (Join-Path $src 'Windarchy.exe'), (Join-Path $src 'restaurar.ps1'), (Join-Path $src 'ajuste-ventanas.ps1') -Destination $dest -Force
Remove-Item (Join-Path $dest 'Mosaico.exe') -Force -ErrorAction SilentlyContinue

# 4. Respaldo de los valores actuales. Se conserva el primero que se guardó de cada ajuste,
#    así reinstalar no pisa tus valores originales con los de Mosaico.
$desk = 'HKCU:\Control Panel\Desktop'
$pers = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$adv  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
$bk = Join-Path $dest 'respaldo.json'
$backup = [ordered]@{}
if (Test-Path $bk) { (Get-Content $bk -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $backup[$_.Name] = $_.Value } }
$d = Get-ItemProperty $desk; $p = Get-ItemProperty $pers -ErrorAction SilentlyContinue; $a = Get-ItemProperty $adv -ErrorAction SilentlyContinue
$actual = [ordered]@{
    WallPaper = $d.WallPaper; WallpaperStyle = $d.WallpaperStyle; TileWallpaper = $d.TileWallpaper
    AppsUseLightTheme = $p.AppsUseLightTheme; SystemUsesLightTheme = $p.SystemUsesLightTheme; EnableTransparency = $p.EnableTransparency
    WindowArrangementActive = $d.WindowArrangementActive
    EnableSnapAssistFlyout = $a.EnableSnapAssistFlyout; EnableSnapBar = $a.EnableSnapBar; SnapAssist = $a.SnapAssist
    HideIcons = $a.HideIcons
}
foreach ($k in $actual.Keys) { if (-not $backup.Contains($k)) { $backup[$k] = $actual[$k] } }
$backup | ConvertTo-Json | Out-File $bk -Encoding utf8

# 5. Fondo de pantalla minimalista (lo genera Mosaico en el color del tema guardado)
$png = Join-Path $dest 'fondo.png'
Start-Process (Join-Path $dest 'Windarchy.exe') -ArgumentList '--fondo' -Wait
Set-ItemProperty $desk -Name WallpaperStyle -Value '10'
Set-ItemProperty $desk -Name TileWallpaper -Value '0'
[MosaicoWin]::SystemParametersInfo(0x14, 0, $png, 3) | Out-Null

# 6. Modo oscuro, sin transparencias
if (-not (Test-Path $pers)) { New-Item -Path $pers -Force | Out-Null }
Set-ItemProperty $pers -Name AppsUseLightTheme -Value 0 -Type DWord
Set-ItemProperty $pers -Name SystemUsesLightTheme -Value 0 -Type DWord
Set-ItemProperty $pers -Name EnableTransparency -Value 0 -Type DWord
$r = [IntPtr]::Zero
[MosaicoWin]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [IntPtr]::Zero, 'ImmersiveColorSet', 2, 3000, [ref]$r) | Out-Null

# 7. Sin "Ajuste de ventanas" de Windows 11 (Mosaico ya coloca las ventanas)
if (-not $MantenerAjuste) { & (Join-Path $dest 'ajuste-ventanas.ps1') | Out-Null }

# 8. Escritorio limpio, sin iconos
if (-not $MantenerIconos) {
    if (-not (Test-Path $adv)) { New-Item -Path $adv -Force | Out-Null }
    Set-ItemProperty $adv -Name HideIcons -Value 1 -Type DWord
    [MosaicoWin]::DesktopIcons($false)
}

# 9. Arranque automático y ejecución
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Mosaico' -Value ('"' + (Join-Path $dest 'Windarchy.exe') + '"')
# Algunas instalaciones de Windows no ejecutan siempre las entradas de "Run": se añade también una tarea al iniciar sesión.
$me  = "$env:USERDOMAIN\$env:USERNAME"
$trg = New-ScheduledTaskTrigger -AtLogOn -User $me; $trg.Delay = 'PT5S'
$set = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew
Register-ScheduledTask -TaskName 'Mosaico' -Action (New-ScheduledTaskAction -Execute (Join-Path $dest 'Windarchy.exe')) -Trigger $trg -Settings $set `
    -Principal (New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Limited) -Description 'Inicia la barra Mosaico al iniciar sesión' -Force | Out-Null

if ($ReiniciarExplorador) {
    Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
    Start-Sleep -Seconds 2
}
Start-Process (Join-Path $dest 'Windarchy.exe')
"Mosaico instalado en $dest"
"Para deshacerlo todo: powershell -ExecutionPolicy Bypass -File `"$dest\restaurar.ps1`""
