# Batchmode ekran görüntüsü. Kullanım: tools/screenshot.ps1 -City istanbul -View overview|district|demo [-DemoLines]
param([string]$City = 'istanbul', [string]$View = 'overview', [switch]$DemoLines)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'unity.ps1')
$root = Split-Path -Parent $PSScriptRoot
$suffix = if ($DemoLines) { '-lines' } else { '' }
$out = Join-Path $root "Logs\shots\$City-$View$suffix.png"
$extra = if ($DemoLines) { @('-demoLines') } else { @() }
$uArgs = @('-executeMethod', 'Peron.EditorTools.ScreenshotTool.Capture',
    '-city', $City, '-view', $View, '-out', "`"$out`"") + $extra
$code = Invoke-Unity -Graphics -UnityArgs $uArgs -LogFile "Logs/shot-$City-$View.log" 6>$null
Write-Output "SHOT $out EXIT=$code"
exit $code
