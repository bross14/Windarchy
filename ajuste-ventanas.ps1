<#
.SYNOPSIS
  Desactiva (o vuelve a activar) el "Ajuste de ventanas" de Windows 11: los diseños que aparecen
  al pasar el ratón por el botón maximizar, la barra superior al arrastrar, las sugerencias de
  ventanas y el ajuste al llevar una ventana a un borde.

.DESCRIPTION
  Solo cambia ajustes del usuario actual (HKCU); no necesita permisos de administrador.
  Pensado para usarse con Mosaico, que ya coloca las ventanas en mosaico.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\ajuste-ventanas.ps1
  Desactiva el ajuste de ventanas.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\ajuste-ventanas.ps1 -Activar
  Vuelve a dejarlo como viene en Windows.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\ajuste-ventanas.ps1 -ReiniciarExplorador
  Además reinicia el Explorador para que el cambio se note al instante (cierra las carpetas abiertas).
#>
param(
    [switch]$Activar,
    [switch]$ReiniciarExplorador
)

$adv  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
$desk = 'HKCU:\Control Panel\Desktop'
$v = if ($Activar) { 1 } else { 0 }

if (-not (Test-Path $adv)) { New-Item -Path $adv -Force | Out-Null }
Set-ItemProperty $adv -Name EnableSnapAssistFlyout -Value $v -Type DWord   # diseños al pasar por "maximizar"
Set-ItemProperty $adv -Name EnableSnapBar          -Value $v -Type DWord   # barra de diseños al arrastrar arriba
Set-ItemProperty $adv -Name SnapAssist             -Value $v -Type DWord   # sugerir qué ventana poner al lado
Set-ItemProperty $desk -Name WindowArrangementActive -Value ([string]$v)   # ajuste al llevar a un borde

Add-Type @'
using System; using System.Runtime.InteropServices;
public class AjusteVentanas {
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
}
'@
# SPI_SETWINARRANGEMENT: aplica el cambio de "ajuste a los bordes" sin cerrar sesión
[AjusteVentanas]::SystemParametersInfo(0x0083, [uint32]$v, [IntPtr]::Zero, 3) | Out-Null
$r = [IntPtr]::Zero
[AjusteVentanas]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [IntPtr]::Zero, 'Policy', 2, 3000, [ref]$r) | Out-Null

if ($ReiniciarExplorador) {
    Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
}

if ($Activar) { "Ajuste de ventanas activado." } else { "Ajuste de ventanas desactivado." }
if (-not $ReiniciarExplorador) { "Si los diseños siguen apareciendo, cierra sesión o usa -ReiniciarExplorador." }
