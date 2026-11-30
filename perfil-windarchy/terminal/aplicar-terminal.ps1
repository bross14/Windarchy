# Aplica la terminal estilo Windarchy: Windows Terminal + PowerShell 7 + Oh My Posh.
# Uso:  powershell -ExecutionPolicy Bypass -File .\aplicar-terminal.ps1
#       powershell -ExecutionPolicy Bypass -File .\aplicar-terminal.ps1 -NoPredeterminada
# Requiere haber instalado antes:
#   winget install Microsoft.WindowsTerminal
#   winget install Microsoft.PowerShell
#   winget install JanDeDobbeleer.OhMyPosh
#   oh-my-posh font install JetBrainsMono

param([switch]$NoPredeterminada)

$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot

# 1. Windows Terminal: buscar el paquete instalado y copiar settings.json
$paquete = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -ErrorAction SilentlyContinue |
    Where-Object Name -like 'Microsoft.WindowsTerminal_*' | Select-Object -First 1

if (-not $paquete) {
    throw "Windows Terminal no esta instalado. Ejecuta: winget install Microsoft.WindowsTerminal"
}

$wtDir = Join-Path $paquete.FullName 'LocalState'
New-Item -ItemType Directory -Force $wtDir | Out-Null
$wtSettings = Join-Path $wtDir 'settings.json'
if (Test-Path $wtSettings) { Copy-Item $wtSettings "$wtSettings.bak" -Force }
Copy-Item (Join-Path $src 'settings.json') $wtSettings -Force
"Windows Terminal: $wtSettings"

# 2. Oh My Posh: tema y ruta
$ompDir = Join-Path $env:USERPROFILE '.config\oh-my-posh'
New-Item -ItemType Directory -Force $ompDir | Out-Null
Copy-Item (Join-Path $src 'windarchy.omp.json') (Join-Path $ompDir 'windarchy.omp.json') -Force
"Oh My Posh:    $(Join-Path $ompDir 'windarchy.omp.json')"

# 3. Perfil de PowerShell 7
$profilePath = Join-Path $env:USERPROFILE 'Documents\PowerShell\profile.ps1'
New-Item -ItemType Directory -Force (Split-Path $profilePath) | Out-Null
if (Test-Path $profilePath) { Copy-Item $profilePath "$profilePath.bak" -Force }
Copy-Item (Join-Path $src 'profile.ps1') $profilePath -Force
"PowerShell 7:  $profilePath"

# 4. Comprobaciones
if (-not (Get-Command oh-my-posh -ErrorAction SilentlyContinue)) {
    "Aviso: oh-my-posh no esta en el PATH. Ejecuta: winget install JanDeDobbeleer.OhMyPosh"
}
$fuente = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts\JetBrainsMonoNerdFont-Regular.ttf'
if (-not (Test-Path $fuente)) {
    "Aviso: falta JetBrainsMono NF. Ejecuta: oh-my-posh font install JetBrainsMono"
}
if (-not (Get-Command pwsh -ErrorAction SilentlyContinue)) {
    "Aviso: PowerShell 7 no esta en el PATH. Ejecuta: winget install Microsoft.PowerShell"
}

# 5. Windows Terminal como terminal predeterminada del sistema
if (-not $NoPredeterminada) {
    New-Item 'HKCU:\Console\%%Startup' -Force | Out-Null
    Set-ItemProperty 'HKCU:\Console\%%Startup' -Name DelegationConsole  -Value '{2EACA947-7F5F-4CFA-BA87-8F7FBEEFBE69}'
    Set-ItemProperty 'HKCU:\Console\%%Startup' -Name DelegationTerminal -Value '{E12CFF52-A866-4C77-9A90-F570A7AA2C6B}'
    "Terminal predeterminada: Windows Terminal"
}

"Listo. Abre una ventana nueva de Windows Terminal (Super + Intro en Mosaico)."
