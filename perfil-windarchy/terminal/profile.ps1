# Perfil de PowerShell 7 — estilo Windarchy (Tokyo Night)
# Generado por la configuración de Mosaico.

$ompConfig = Join-Path $env:USERPROFILE '.config\oh-my-posh\windarchy.omp.json'

if (Get-Command oh-my-posh -ErrorAction SilentlyContinue) {
    if (Test-Path $ompConfig) {
        oh-my-posh init pwsh --config $ompConfig | Invoke-Expression
    }
    else {
        oh-my-posh init pwsh | Invoke-Expression
    }
}
