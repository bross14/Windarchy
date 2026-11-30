# Instala las apps de código abierto del perfil Windarchy, portables y sin administrador.
# Uso:  powershell -ExecutionPolicy Bypass -File .\instalar-apps.ps1
# - Descarga la última versión desde el repositorio oficial de cada proyecto en GitHub.
# - Comprueba el SHA256 publicado por GitHub; si no coincide, no instala esa app.
# - Instala en %LOCALAPPDATA%\Mosaico\apps\<app> y añade su carpeta al PATH del usuario.
# - Es idempotente: si una app ya está, no la vuelve a descargar (usa -Actualizar para forzarlo).
param([switch]$Actualizar)

$ErrorActionPreference = 'Stop'
$base = Join-Path $env:LOCALAPPDATA 'Mosaico\apps'
$dl = Join-Path $base '_descargas'
New-Item -ItemType Directory -Force $base, $dl | Out-Null

# nombre, repositorio, patrón del archivo, ejecutable (relativo a la carpeta de la app)
$apps = @(
    @{ n = 'alacritty'; r = 'alacritty/alacritty';          m = 'portable\.exe$';                      exe = 'alacritty.exe' },
    @{ n = 'yazi';      r = 'sxyazi/yazi';                  m = '^yazi-x86_64-pc-windows-msvc\.zip$';  exe = 'yazi-x86_64-pc-windows-msvc\yazi.exe' },
    @{ n = 'neovim';    r = 'neovim/neovim';                m = '^nvim-win64\.zip$';                   exe = 'nvim-win64\bin\nvim.exe' },
    @{ n = 'btop';      r = 'aristocratos/btop4win';        m = '^btop4win-x64\.zip$';                 exe = 'btop4win\btop4win.exe' },
    @{ n = 'mpv';       r = 'shinchiro/mpv-winbuild-cmake'; m = '^mpv-x86_64-v3-.*\.7z$';              exe = 'mpv.exe' }
)

foreach ($a in $apps) {
    $dir = Join-Path $base $a.n
    $exe = Join-Path $dir $a.exe
    if ((Test-Path $exe) -and -not $Actualizar) { "{0,-10} ya instalada" -f $a.n; continue }
    try {
        $rel = Invoke-RestMethod "https://api.github.com/repos/$($a.r)/releases/latest" -Headers @{ 'User-Agent' = 'ps-client' }
        $asset = $rel.assets | Where-Object { $_.name -match $a.m } | Select-Object -First 1
        if (-not $asset) { throw "no se encontró el archivo en la versión $($rel.tag_name)" }
        $file = Join-Path $dl $asset.name
        Invoke-WebRequest $asset.browser_download_url -OutFile $file -Headers @{ 'User-Agent' = 'ps-client' }
        $hash = (Get-FileHash $file -Algorithm SHA256).Hash.ToLower()
        if ($asset.digest -and $asset.digest -ne "sha256:$hash") { throw "SHA256 no coincide; no se instala" }
        if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
        New-Item -ItemType Directory $dir | Out-Null
        if ($file -like '*.zip') { Expand-Archive $file -DestinationPath $dir }
        elseif ($file -like '*.7z') { tar -xf $file -C $dir; if ($LASTEXITCODE -ne 0) { throw "no se pudo descomprimir" } }
        else { Copy-Item $file $exe }
        "{0,-10} {1} instalada" -f $a.n, $rel.tag_name
    }
    catch { "{0,-10} ERROR: {1}" -f $a.n, $_.Exception.Message }
}

# PATH del usuario (no necesita administrador)
$path = [Environment]::GetEnvironmentVariable('Path', 'User')
$parts = @($path -split ';' | Where-Object { $_ })
foreach ($a in $apps) {
    $d = Split-Path (Join-Path (Join-Path $base $a.n) $a.exe)
    if ((Test-Path $d) -and ($parts -notcontains $d)) { $parts += $d; "PATH += $d" }
}
[Environment]::SetEnvironmentVariable('Path', ($parts -join ';'), 'User')

# Configuración con Tokyo Night. Si ya existía un archivo, se guarda como .bak.
# -NoPisar: no se toca un archivo que ya exista (para configuraciones personales como la de Neovim).
function Copy-Config($origen, $destino, [switch]$NoPisar) {
    New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null
    if (Test-Path $destino) {
        if ($NoPisar) { "Se deja tal cual (ya existe): $destino"; return }
        if ((Get-FileHash $destino).Hash -eq (Get-FileHash (Join-Path $PSScriptRoot $origen)).Hash) { "Al día: $destino"; return }
        Copy-Item $destino "$destino.bak" -Force
    }
    Copy-Item (Join-Path $PSScriptRoot $origen) $destino -Force
    "Copiado: $destino"
}
Copy-Config 'alacritty.toml'   (Join-Path $env:APPDATA 'alacritty\alacritty.toml')
Copy-Config 'yazi-theme.toml'  (Join-Path $env:APPDATA 'yazi\config\theme.toml')
Copy-Config 'mpv.conf'         (Join-Path $env:APPDATA 'mpv\mpv.conf')
Copy-Config 'nvim-init.lua'    (Join-Path $env:LOCALAPPDATA 'nvim\init.lua') -NoPisar
Copy-Config 'apps.txt'         (Join-Path $base 'apps.txt')

# btop4win trae el tema tokyo-night: solo hay que elegirlo en su btop.conf
$btop = Join-Path $base 'btop\btop4win\btop.conf'
if (Test-Path $btop) {
    $t = Get-Content $btop -Raw
    $n = $t -replace '(?m)^color_theme = .*$', 'color_theme = "tokyo-night"' -replace '(?m)^theme_background = .*$', 'theme_background = False'
    if ($n -ne $t) { Copy-Item $btop "$btop.bak" -Force; [IO.File]::WriteAllText($btop, $n); "btop: tema tokyo-night" } else { "btop: tema al día" }
}

"Listo. El lanzador de Mosaico (Super) ya muestra las apps. Abre una terminal nueva para que el PATH se actualice."
