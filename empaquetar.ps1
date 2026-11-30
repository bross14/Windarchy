# Empaqueta el proyecto para instalarlo en un Windows limpio: dist\Mosaico-windarchy-AAAAMMDD.zip
# Lleva el codigo fuente, los scripts y el perfil. No lleva exes, registros ni estado de este equipo:
# el instalador compila Mosaico alli mismo con el compilador de C# que trae Windows.
# Uso:  powershell -ExecutionPolicy Bypass -File .\empaquetar.ps1
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$dist = Join-Path $src 'dist'
$nombre = 'Mosaico-windarchy-' + (Get-Date -Format 'yyyyMMdd')
$tmp = Join-Path $env:TEMP $nombre
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Force $tmp, $dist | Out-Null

# Raiz: codigo, scripts y documentacion
$raiz = @(Get-ChildItem $src -File -Filter '*.cs') + @(Get-ChildItem $src -File | Where-Object { $_.Name -in @(
    'build.ps1', 'instalar.ps1', 'instalar-todo.ps1', 'instalar-uiaccess.ps1', 'restaurar.ps1', 'ajuste-ventanas.ps1',
    'empaquetar.ps1', 'mosaico-uia.manifest', 'README.md', 'README.en.md', 'INSTALAR.md', '.gitignore') })
$raiz | Copy-Item -Destination $tmp
# Perfil Windarchy completo (ajustes, atajos, reglas, terminal y apps), sin copias .bak
Copy-Item (Join-Path $src 'perfil-windarchy') $tmp -Recurse
Get-ChildItem (Join-Path $tmp 'perfil-windarchy') -Recurse -File | Where-Object { $_.Extension -in '.bak', '.log' } | Remove-Item -Force

$zip = Join-Path $dist "$nombre.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $tmp '*') -DestinationPath $zip
Remove-Item $tmp -Recurse -Force
$n = (Get-ChildItem $src -File -Filter '*.cs').Count
"Paquete: $zip ({0:N0} KB, {1} archivos .cs)" -f ((Get-Item $zip).Length / 1KB), $n
"En el Windows limpio: descomprimir y ejecutar  powershell -ExecutionPolicy Bypass -File .\instalar-todo.ps1"
