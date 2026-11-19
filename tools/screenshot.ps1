# Batchmode ekran görüntüsü. Kullanım: tools/screenshot.ps1 -City istanbul -View overview|district
param([string]$City = 'istanbul', [string]$View = 'overview')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'unity.ps1')
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "Logs\shots\$City-$View.png"
$code = Invoke-Unity -Graphics -UnityArgs @('-executeMethod', 'Peron.EditorTools.ScreenshotTool.Capture',
    '-city', $City, '-view', $View, '-out', "`"$out`"") -LogFile "Logs/shot-$City-$View.log" 6>$null
Write-Output "SHOT $out EXIT=$code"
exit $code
