# Builds and validates a city package. Usage: tools/build-city.ps1 [-City istanbul]
param([string]$City = 'istanbul')
$ErrorActionPreference = 'Stop'
$cb = Join-Path $PSScriptRoot 'citybuilder'
$py = Join-Path $cb '.venv\Scripts\python.exe'
if (-not (Test-Path $py)) {
    python -m venv (Join-Path $cb '.venv')
    & $py -m pip install -q -r (Join-Path $cb 'requirements.txt')
}
Push-Location $cb
try {
    & $py -m citybuilder build $City
    exit $LASTEXITCODE
} finally { Pop-Location }
