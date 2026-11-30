# Compila Windarchy.exe con el compilador de C# que trae Windows (.NET Framework 4.x). No necesita instalar nada.
#   build.ps1             -> Windarchy.exe normal (desarrollo, pruebas, instalacion en %LOCALAPPDATA%)
#   build.ps1 -UIAccess   -> Mosaico-uia\Windarchy.exe con permiso de accesibilidad, firmado con el certificado
#                            local "Mosaico (firma local)". Se instala con instalar-uiaccess.ps1 (pide administrador).
param([switch]$UIAccess)

$fw  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wm  = Join-Path $env:WINDIR 'System32\WinMetadata'
$refs = @(
    'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Management.dll',
    'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll',
    (Join-Path $fw 'System.Runtime.dll'), (Join-Path $fw 'System.Runtime.InteropServices.WindowsRuntime.dll'),
    (Join-Path $wm 'Windows.Foundation.winmd'), (Join-Path $wm 'Windows.Media.winmd'), (Join-Path $wm 'Windows.Devices.winmd'),
    (Join-Path $wm 'Windows.Storage.winmd'), (Join-Path $wm 'Windows.System.winmd'),
    (Join-Path $wm 'Windows.UI.winmd'), (Join-Path $wm 'Windows.ApplicationModel.winmd')
) | ForEach-Object { "/r:$_" }

$out = Join-Path $PSScriptRoot 'Windarchy.exe'
$extra = @()
if ($UIAccess) {
    $dir = Join-Path $PSScriptRoot 'Mosaico-uia'
    New-Item -ItemType Directory -Force $dir | Out-Null
    $out = Join-Path $dir 'Windarchy.exe'
    $extra = @("/win32manifest:$(Join-Path $PSScriptRoot 'mosaico-uia.manifest')")
}

& (Join-Path $fw 'csc.exe') /nologo /target:winexe /optimize+ /out:"$out" $refs $extra "$PSScriptRoot\*.cs"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
"Compilado: $out"

if ($UIAccess) {
    # Certificado propio solo para firmar codigo: no es una autoridad (CA=false), asi que no puede emitir otros
    # certificados (por ejemplo, de webs). La clave privada no se puede exportar.
    $subject = 'CN=Mosaico (firma local)'
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date).AddDays(7) } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation Cert:\CurrentUser\My `
            -KeyExportPolicy NonExportable -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
            -NotAfter (Get-Date).AddYears(5) -TextExtension @('2.5.29.19={text}false')
        "Certificado creado: $($cert.Thumbprint)"
    }
    $sig = Set-AuthenticodeSignature -FilePath $out -Certificate $cert -HashAlgorithm SHA256
    "Firmado con $($cert.Thumbprint): $($sig.Status)"
    $cert.Thumbprint | Set-Content (Join-Path $dir 'certificado.txt')
}
