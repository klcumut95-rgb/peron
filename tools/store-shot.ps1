# Mağaza görseli için serbest kamera görüntüsü (ScreenshotTool -view free).
# Örnek: tools/store-shot.ps1 -Out Logs/store/key.png -City istanbul -X 41500 -Y 21500 -Alt 2500 -Pitch 35 -Yaw 20 -Look sunset -W 3840 -H 2160 -Today
param([Parameter(Mandatory)][string]$Out, [string]$City = 'istanbul', [double]$X, [double]$Y, [double]$Alt = 3000,
    [double]$Pitch = 40, [double]$Yaw = 0, [string]$Look = 'noon', [int]$W = 1920, [int]$H = 1080, [switch]$Today)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'unity.ps1')
$inv = [Globalization.CultureInfo]::InvariantCulture
$uArgs = @('-executeMethod', 'Peron.EditorTools.ScreenshotTool.Capture', '-city', $City, '-view', 'free', '-out', "`"$Out`"",
    '-x', $X.ToString($inv), '-y', $Y.ToString($inv), '-alt', $Alt.ToString($inv), '-pitch', $Pitch.ToString($inv),
    '-yaw', $Yaw.ToString($inv), '-look', $Look, '-w', $W, '-h', $H)
if ($Today) { $uArgs += '-today' }
$code = Invoke-Unity -Graphics -UnityArgs $uArgs -LogFile 'Logs/store-shot.log' 6>$null
Write-Output "SHOT $Out EXIT=$code"
exit $code
