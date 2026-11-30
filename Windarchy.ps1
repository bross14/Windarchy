<#
.SYNOPSIS
  Instalador de Windarchy (Mosaico + perfil Windarchy): de un Windows limpio al entorno completo.
  La forma mas facil de lanzarlo es hacer doble clic en "Instalar Windarchy.cmd".

.DESCRIPTION
  Pasos (todos se pueden repetir sin romper nada):
    1. Comprobaciones (Windows, compilador de C#, winget)
    2. Compila Windarchy.exe
    3. Instala Mosaico en %LOCALAPPDATA%\Mosaico (instalar.ps1: arranque automatico, fondo, modo oscuro, sin Snap)
    4. Fuentes: JetBrains Mono (para Mosaico) y JetBrainsMono Nerd Font (para la terminal), sin administrador
    5. Perfil Windarchy: ajustes, atajos y reglas (perfil-windarchy\aplicar.ps1)
    6. Apps de codigo abierto portables: Alacritty, yazi, Neovim, btop, mpv (perfil-windarchy\apps\instalar-apps.ps1)
    7. Terminal: PowerShell 7 y Oh My Posh con winget (opcional) y su configuracion
    8. Permiso de accesibilidad UIAccess (opcional; pide UAC una vez): atajos y mosaico tambien con ventanas de administrador
    9. Pasos que Windows no deja automatizar: "No molestar" y gestos de 3 dedos en "Nada"
  Todo lo descargado viene del repositorio oficial de cada proyecto en GitHub y se comprueba su SHA256.
  Registro completo en %LOCALAPPDATA%\Mosaico\windarchy-instalar.log

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\Windarchy.ps1 -Prueba      # solo muestra lo que haria
#>
param(
    [switch]$Prueba,        # no cambia nada: muestra los pasos y lo que ya esta hecho
    [switch]$SinApps,       # no descarga las apps portables
    [switch]$SinFuentes,    # no descarga fuentes
    [switch]$SinWinget,     # no instala PowerShell 7 ni Oh My Posh
    [switch]$SinUIAccess,   # no instala el permiso de accesibilidad (no pide UAC)
    [switch]$SinSesion      # no arrancar en modo sesion
)

$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
# Si la carpeta viene de un ZIP descargado, Windows marca los archivos como "de Internet": se desbloquean
# para que los scripts que se llaman despues no pidan confirmacion.
if (-not $Prueba) { Get-ChildItem $src -Recurse -File | Unblock-File -ErrorAction SilentlyContinue }
$data = Join-Path $env:LOCALAPPDATA 'Mosaico'
New-Item -ItemType Directory -Force $data | Out-Null
$log = Join-Path $data 'windarchy-instalar.log'
if (-not $Prueba) { Start-Transcript -Path $log -Append | Out-Null }
$resumen = New-Object System.Collections.Generic.List[string]

function Paso($n, $t) { ""; "== $n. $t" }
function Hecho($t) { $p = $(if ($Prueba) { 'HARIA ' } else { 'OK    ' }); "   $p$t"; $script:resumen.Add("$p$t") }
function Aviso($t) { "   !!  $t"; $script:resumen.Add("AVISO $t") }
function Ejecutar($desc, [scriptblock]$b) {
    if ($Prueba) { "   (prueba) $desc"; return }
    & $b
}
function Script-PS($ruta, $argumentos) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File $ruta @argumentos
    if ($LASTEXITCODE -ne 0) { throw "$([IO.Path]::GetFileName($ruta)) termino con codigo $LASTEXITCODE" }
}
# Descarga del ultimo release de GitHub con comprobacion de SHA256 (digest publicado por GitHub)
function Descargar-GitHub($repo, $patron, $carpeta) {
    $rel = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ 'User-Agent' = 'ps-client' }
    $a = $rel.assets | Where-Object { $_.name -match $patron } | Select-Object -First 1
    if (-not $a) { throw "No hay '$patron' en $repo $($rel.tag_name)" }
    New-Item -ItemType Directory -Force $carpeta | Out-Null
    $f = Join-Path $carpeta $a.name
    Invoke-WebRequest $a.browser_download_url -OutFile $f -Headers @{ 'User-Agent' = 'ps-client' }
    $h = (Get-FileHash $f -Algorithm SHA256).Hash.ToLower()
    if ($a.digest -and $a.digest -ne "sha256:$h") { Remove-Item $f -Force; throw "SHA256 no coincide para $($a.name)" }
    return $f
}

try {
    # ---------------------------------------------------------------- 1
    Paso 1 'Comprobaciones'
    $os = [Environment]::OSVersion.Version
    "   Windows $($os.Major).$($os.Minor) build $($os.Build)"
    if ($os.Build -lt 19041) { Aviso "Windows antiguo (build $($os.Build)); Mosaico esta probado en Windows 11." }
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { throw "Falta el compilador de C# de .NET Framework 4 ($csc)." }
    Hecho 'Compilador de C# de Windows disponible'
    $winget = [bool](Get-Command winget -ErrorAction SilentlyContinue)
    if ($winget) { Hecho 'winget disponible' } else { Aviso 'winget no esta: se omite PowerShell 7 y Oh My Posh' }

    # ---------------------------------------------------------------- 2
    Paso 2 'Compilar Mosaico'
    Ejecutar 'build.ps1' {
        Script-PS (Join-Path $src 'build.ps1') @()
        $f = Start-Process (Join-Path $src 'Windarchy.exe') -ArgumentList '--pruebas' -Wait -PassThru
        if ($f.ExitCode -ne 0) { throw "Las pruebas de Mosaico fallan ($($f.ExitCode)); mira pruebas.log" }
    }
    Hecho 'Mosaico compilado y pruebas correctas'

    # ---------------------------------------------------------------- 3
    Paso 3 'Instalar Mosaico'
    Ejecutar 'instalar.ps1' {
        Set-Content (Join-Path $data 'sin-sesion-una-vez') ''   # que no entre en la sesion mientras se instala
        Script-PS (Join-Path $src 'instalar.ps1') @()
    }
    Hecho "Mosaico en $data, arranca al iniciar sesion"

    # ---------------------------------------------------------------- 4
    Paso 4 'Fuentes'
    $fMosaico = Join-Path $data 'fuentes'
    $fUsuario = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts'
    $tieneJB = (Test-Path $fMosaico) -and (Get-ChildItem $fMosaico -Filter 'JetBrainsMono-*.ttf' -ErrorAction SilentlyContinue)
    $tieneNF = Get-ChildItem $fUsuario -Filter 'JetBrainsMonoNerdFont-*.ttf' -ErrorAction SilentlyContinue
    if ($SinFuentes) { Aviso 'Fuentes omitidas (-SinFuentes)' }
    else {
        if ($tieneJB) { Hecho 'JetBrains Mono ya esta en Mosaico\fuentes' }
        else {
            Ejecutar 'descargar JetBrains Mono (JetBrains/JetBrainsMono)' {
                $tmp = Join-Path $env:TEMP 'mosaico-fuentes'; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
                $zip = Descargar-GitHub 'JetBrains/JetBrainsMono' '^JetBrainsMono-[\d.]+\.zip$' $tmp
                Expand-Archive $zip -DestinationPath (Join-Path $tmp 'jb')
                New-Item -ItemType Directory -Force $fMosaico | Out-Null
                Get-ChildItem (Join-Path $tmp 'jb') -Recurse -Filter 'JetBrainsMono-*.ttf' | Where-Object { $_.Directory.Name -eq 'ttf' } |
                    Where-Object { $_.Name -match '-(Regular|Bold|Italic|BoldItalic|Medium)\.ttf$' } | Copy-Item -Destination $fMosaico -Force
            }
            Hecho 'JetBrains Mono para la barra de Mosaico'
        }
        if ($tieneNF) { Hecho 'JetBrainsMono Nerd Font ya instalada' }
        else {
            Ejecutar 'descargar e instalar JetBrainsMono Nerd Font (ryanoasis/nerd-fonts) para el usuario' {
                $tmp = Join-Path $env:TEMP 'mosaico-nf'; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
                $tx = Descargar-GitHub 'ryanoasis/nerd-fonts' '^JetBrainsMono\.tar\.xz$' $tmp
                $dst = Join-Path $tmp 'nf'; New-Item -ItemType Directory -Force $dst | Out-Null
                tar -xf $tx -C $dst; if ($LASTEXITCODE -ne 0) { throw 'No se pudo descomprimir la Nerd Font' }
                New-Item -ItemType Directory -Force $fUsuario | Out-Null
                $reg = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts'
                if (-not (Test-Path $reg)) { New-Item $reg -Force | Out-Null }
                Get-ChildItem $dst -Filter 'JetBrainsMonoNerdFont-*.ttf' | Where-Object { $_.Name -match '-(Regular|Bold|Italic|BoldItalic)\.ttf$' } | ForEach-Object {
                    $to = Join-Path $fUsuario $_.Name; Copy-Item $_.FullName $to -Force
                    Set-ItemProperty $reg -Name ($_.BaseName + ' (TrueType)') -Value $to
                }
            }
            Hecho 'JetBrainsMono Nerd Font para la terminal'
        }
    }

    # ---------------------------------------------------------------- 5
    Paso 5 'Perfil Windarchy'
    Ejecutar 'perfil-windarchy\aplicar.ps1' {
        Script-PS (Join-Path $src 'perfil-windarchy\aplicar.ps1') @()
        if ($SinSesion) {
            $ini = Join-Path $data 'ajustes.ini'
            (Get-Content $ini) -replace '^sesion_al_iniciar=.*', 'sesion_al_iniciar=0' | Set-Content $ini -Encoding UTF8
        }
    }
    Hecho ('Perfil aplicado' + ($(if ($SinSesion) { ' (sin arrancar en modo sesion)' } else { ' (arranca en modo sesion)' })))

    # ---------------------------------------------------------------- 6
    Paso 6 'Apps de codigo abierto'
    if ($SinApps) { Aviso 'Apps omitidas (-SinApps)' }
    else {
        Ejecutar 'perfil-windarchy\apps\instalar-apps.ps1' { Script-PS (Join-Path $src 'perfil-windarchy\apps\instalar-apps.ps1') @() }
        Hecho 'Alacritty, yazi, Neovim, btop y mpv'
    }

    # ---------------------------------------------------------------- 7
    Paso 7 'Terminal'
    if ($winget -and -not $SinWinget) {
        foreach ($p in @(@('Microsoft.PowerShell', 'pwsh'), @('JanDeDobbeleer.OhMyPosh', 'oh-my-posh'))) {
            if (Get-Command $p[1] -ErrorAction SilentlyContinue) { Hecho "$($p[0]) ya instalado"; continue }
            Ejecutar "winget install $($p[0])" {
                winget install --id $p[0] -e --scope user --accept-source-agreements --accept-package-agreements --disable-interactivity
                if ($LASTEXITCODE -ne 0) { winget install --id $p[0] -e --accept-source-agreements --accept-package-agreements --disable-interactivity }
            }
            Hecho "$($p[0])"
        }
        $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
    }
    # Alacritty abre pwsh; sin PowerShell 7 se usa Windows PowerShell
    $ala = Join-Path $env:APPDATA 'alacritty\alacritty.toml'
    if ((Test-Path $ala) -and -not (Get-Command pwsh -ErrorAction SilentlyContinue)) {
        Ejecutar 'Alacritty con powershell.exe (no hay pwsh)' { (Get-Content $ala -Raw) -replace 'program = "pwsh.exe"', 'program = "powershell.exe"' | Set-Content $ala -Encoding UTF8 }
        Aviso 'Sin PowerShell 7: Alacritty usa Windows PowerShell'
    }
    if (Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Microsoft.WindowsTerminal_*' -ErrorAction SilentlyContinue) {
        Ejecutar 'perfil-windarchy\terminal\aplicar-terminal.ps1' { Script-PS (Join-Path $src 'perfil-windarchy\terminal\aplicar-terminal.ps1') @() }
        Hecho 'Windows Terminal, Oh My Posh y perfil de PowerShell con Tokyo Night'
    } else { Aviso 'Windows Terminal no esta; se usa Alacritty' }

    # ---------------------------------------------------------------- 8
    Paso 8 'Permiso de accesibilidad (UIAccess)'
    if ($SinUIAccess) { Aviso 'Omitido (-SinUIAccess): los atajos no funcionaran con ventanas de administrador' }
    else {
        Ejecutar 'build.ps1 -UIAccess e instalar-uiaccess.ps1 (aviso de UAC)' {
            Script-PS (Join-Path $src 'build.ps1') @('-UIAccess')
            Script-PS (Join-Path $src 'instalar-uiaccess.ps1') @()
        }
        Hecho 'Mosaico en C:\Program Files\Mosaico con permiso de accesibilidad'
    }

    # ---------------------------------------------------------------- 9
    Paso 9 'Pasos a mano (Windows no deja automatizarlos)'
    '   a) Configuracion > Sistema > Notificaciones > activar "No molestar"'
    '      (Windows deja de mostrar sus avisos y Mosaico los muestra con su estilo)'
    '   b) Configuracion > Bluetooth y dispositivos > Panel tactil > Gestos de tres dedos > Deslizar: "Nada"'
    '      (los gestos de 3 dedos los hace Mosaico: cambiar de escritorio, vista general, cajon)'
    if (-not $Prueba) { Start-Process 'ms-settings:notifications'; Start-Sleep 1; Start-Process 'ms-settings:devices-touchpad' }

    ""; "== Resumen"; $resumen | ForEach-Object { "   $_" }
    ""; "Listo. Cierra sesion y vuelve a entrar (o reinicia) para arrancar directamente en Mosaico."
    "Para deshacer: instalar-uiaccess.ps1 -Quitar y luego %LOCALAPPDATA%\Mosaico\restaurar.ps1"
}
catch { ""; "ERROR: $($_.Exception.Message)"; "Registro: $log"; exit 1 }
finally { if (-not $Prueba) { Stop-Transcript | Out-Null } }
