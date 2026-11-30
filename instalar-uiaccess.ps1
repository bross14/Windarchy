# Instala Mosaico con permiso de accesibilidad (UIAccess): los atajos y el mosaico funcionan tambien con
# ventanas de administrador, sin que Mosaico sea administrador. Pide administrador UNA vez (aviso de UAC).
#
# Antes:   powershell -ExecutionPolicy Bypass -File build.ps1 -UIAccess
# Instalar o actualizar:  powershell -ExecutionPolicy Bypass -File instalar-uiaccess.ps1
# Deshacer (vuelve a la instalacion normal en %LOCALAPPDATA%\Mosaico):
#          powershell -ExecutionPolicy Bypass -File instalar-uiaccess.ps1 -Quitar
#
# Que hace:
#  1. Pone el certificado publico "Mosaico (firma local)" (solo firma de codigo, no es una autoridad) en
#     "Entidades de certificacion raiz de confianza" y "Editores de confianza" del equipo.
#  2. Copia Mosaico-uia\Windarchy.exe a C:\Program Files\Mosaico (Windows exige esa carpeta para UIAccess).
#  3. Apunta el arranque automatico (Run y tarea "Mosaico") a ese exe. Los datos siguen en %LOCALAPPDATA%\Mosaico.
#  4. Arranca Mosaico SIN privilegios (a traves de explorer).
param([switch]$Quitar)

$ErrorActionPreference = 'Stop'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    "Se necesita administrador: Windows mostrara un aviso de UAC."
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($Quitar) { $a += '-Quitar' }
    $p = Start-Process powershell -Verb RunAs -ArgumentList $a -Wait -PassThru
    exit $p.ExitCode
}

$log = Join-Path $env:LOCALAPPDATA 'Mosaico\instalar-uiaccess.log'
Start-Transcript -Path $log -Append | Out-Null
try {
    $pf = Join-Path $env:ProgramFiles 'Mosaico'
    $pfExe = Join-Path $pf 'Windarchy.exe'
    $localExe = Join-Path $env:LOCALAPPDATA 'Mosaico\Windarchy.exe'
    $subject = 'CN=Mosaico (firma local)'

    function Set-Arranque($exe) {
        Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Mosaico' -Value ('"' + $exe + '"')
        $t = Get-ScheduledTask -TaskName 'Mosaico' -ErrorAction SilentlyContinue
        if ($t) { Set-ScheduledTask -TaskName 'Mosaico' -Action (New-ScheduledTaskAction -Execute $exe) | Out-Null }
        "Arranque automatico -> $exe"
    }
    function Stop-Mosaico {
        # Tambien el Mosaico.exe de versiones anteriores
        $todos = $pfExe, $localExe, (Join-Path $pf 'Mosaico.exe'), (Join-Path $env:LOCALAPPDATA 'Mosaico\Mosaico.exe')
        foreach ($e in $todos) { if (Test-Path $e) { try { & $e --salir } catch { } } }
        for ($i = 0; $i -lt 30 -and (Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 300 }
        Get-Process Windarchy, Mosaico -ErrorAction SilentlyContinue | Stop-Process -Force
    }
    # Arrancar sin privilegios: lo lanza explorer, que no es administrador. Esta vez sin entrar solo en la sesion,
    # para no ocultar las ventanas de quien esta instalando.
    function Start-SinPrivilegios($exe) {
        Set-Content (Join-Path $env:LOCALAPPDATA 'Mosaico\sin-sesion-una-vez') '' -ErrorAction SilentlyContinue
        Start-Process explorer.exe -ArgumentList "`"$exe`""
    }

    if ($Quitar) {
        Stop-Mosaico
        foreach ($store in 'Root', 'TrustedPublisher') {
            Get-ChildItem "Cert:\LocalMachine\$store" | Where-Object Subject -eq $subject | ForEach-Object { Remove-Item $_.PSPath; "Certificado quitado de LocalMachine\$store" }
        }
        if (Test-Path $pf) { Remove-Item $pf -Recurse -Force; "Borrado $pf" }
        if (Test-Path $localExe) { Set-Arranque $localExe; Start-SinPrivilegios $localExe }
        "Listo: Mosaico vuelve a la instalacion normal."
        return
    }

    $src = Join-Path $PSScriptRoot 'Mosaico-uia\Windarchy.exe'
    if (-not (Test-Path $src)) { throw "No existe $src. Compila antes con: build.ps1 -UIAccess" }
    $sig = Get-AuthenticodeSignature $src
    if (-not $sig.SignerCertificate -or $sig.SignerCertificate.Subject -ne $subject) { throw "$src no esta firmado con '$subject'." }
    $cert = $sig.SignerCertificate

    # 1. Confianza en el certificado publico (nunca la clave privada)
    $cer = Join-Path $env:TEMP 'mosaico-firma.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    foreach ($store in 'Root', 'TrustedPublisher') {
        if (-not (Get-ChildItem "Cert:\LocalMachine\$store" | Where-Object Thumbprint -eq $cert.Thumbprint)) {
            Import-Certificate -FilePath $cer -CertStoreLocation "Cert:\LocalMachine\$store" | Out-Null
            "Certificado de confianza en LocalMachine\$store"
        }
    }
    Remove-Item $cer -Force

    # 2. Copiar a Program Files
    Stop-Mosaico
    New-Item -ItemType Directory -Force $pf | Out-Null
    Copy-Item $src $pfExe -Force
    Remove-Item (Join-Path $pf 'Mosaico.exe') -Force -ErrorAction SilentlyContinue
    $st = (Get-AuthenticodeSignature $pfExe).Status
    "Copiado a $pfExe (firma: $st)"
    if ($st -ne 'Valid') { throw "La firma no es valida ($st); no se cambia el arranque." }

    # 3 y 4
    Set-Arranque $pfExe
    Start-SinPrivilegios $pfExe
    "Listo: Mosaico con permiso de accesibilidad."
}
catch { "ERROR: $($_.Exception.Message)"; exit 1 }
finally { Stop-Transcript | Out-Null }
