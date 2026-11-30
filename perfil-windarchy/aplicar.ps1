# Aplica el perfil Windarchy a una instalacion existente de Mosaico.
# Uso:  powershell -ExecutionPolicy Bypass -File .\aplicar.ps1
# Si Mosaico no esta instalado, ejecuta antes ..\instalar.ps1.

$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'Mosaico'
$exe = Join-Path $dest 'Windarchy.exe'

if (-not (Test-Path $exe)) {
    throw "No existe $exe. Ejecuta primero ..\instalar.ps1 y vuelve a lanzar este script."
}

foreach ($name in 'ajustes.ini', 'atajos.ini', 'reglas.txt') {
    $src = Join-Path $PSScriptRoot $name
    $dst = Join-Path $dest $name
    if (Test-Path $dst) { Copy-Item $dst "$dst.bak" -Force }
    Copy-Item $src $dst -Force
    "Copiado: $name"
}

if (Get-Process Windarchy -ErrorAction SilentlyContinue) {
    & $exe --accion recargar
    "Perfil aplicado. Mosaico ha recargado la configuracion."
} else {
    Start-Process $exe
    "Perfil aplicado. Mosaico se ha iniciado."
}

$fuentes = Join-Path $dest 'fuentes'
if (-not (Test-Path $fuentes)) {
    "Aviso: no hay carpeta de fuentes. Copia JetBrains Mono (no Nerd Font) en $fuentes y reinicia Mosaico."
}
