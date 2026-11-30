# Empaqueta el proyecto para instalarlo en un Windows limpio: dist\Windarchy-AAAAMMDD.zip
# Dentro va una carpeta "Windarchy" con el codigo fuente, los scripts, el perfil y "Instalar Windarchy.cmd".
# No lleva exes, registros ni estado de este equipo: el instalador compila Windarchy.exe alli mismo con el
# compilador de C# que trae Windows.
# Uso:  powershell -ExecutionPolicy Bypass -File .\empaquetar.ps1
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$dist = Join-Path $src 'dist'
$nombre = 'Windarchy-' + (Get-Date -Format 'yyyyMMdd')
$base = Join-Path $env:TEMP $nombre
$tmp = Join-Path $base 'Windarchy'
if (Test-Path $base) { Remove-Item $base -Recurse -Force }
New-Item -ItemType Directory -Force $tmp, $dist | Out-Null

# Raiz: codigo, scripts y documentacion
$raiz = @(Get-ChildItem $src -File -Filter '*.cs') + @(Get-ChildItem $src -File | Where-Object { $_.Name -in @(
    'Instalar Windarchy.cmd', 'Windarchy.ps1', 'build.ps1', 'instalar.ps1', 'instalar-uiaccess.ps1', 'restaurar.ps1',
    'ajuste-ventanas.ps1', 'empaquetar.ps1', 'mosaico-uia.manifest', 'README.md', 'README.en.md', 'INSTALAR.md',
    'LICENSE', '.gitignore') })
$raiz | Copy-Item -Destination $tmp
# Perfil Windarchy completo (ajustes, atajos, reglas, terminal y apps), sin copias .bak
Copy-Item (Join-Path $src 'perfil-windarchy') $tmp -Recurse
Get-ChildItem (Join-Path $tmp 'perfil-windarchy') -Recurse -File | Where-Object { $_.Extension -in '.bak', '.log' } | Remove-Item -Force

$zip = Join-Path $dist "$nombre.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $tmp -DestinationPath $zip
Remove-Item $base -Recurse -Force
$n = (Get-ChildItem $src -File -Filter '*.cs').Count
"Paquete: $zip ({0:N0} KB, {1} archivos .cs)" -f ((Get-Item $zip).Length / 1KB), $n
"En el Windows limpio: descomprimir y hacer doble clic en 'Instalar Windarchy.cmd'"
