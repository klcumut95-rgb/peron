# Windows build + smoke test. Exit 0 = build succeeded and the player printed PERON_SMOKE_OK.
# -Version 0.2.0 verilirse sürüm ayarlanır (menüde ve kayıtlarda görünür).
param([string]$Version)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'unity.ps1')
$root = Split-Path -Parent $PSScriptRoot

$unityArgs = @('-quit', '-executeMethod', 'Peron.EditorTools.BuildScript.BuildWindows')
if ($Version) { $unityArgs += @('-peronVersion', $Version) }
$code = Invoke-Unity -UnityArgs $unityArgs -LogFile 'Logs/build.log' 6>$null
Select-String -Path (Join-Path $root 'Logs/build.log') -Pattern 'PERON_BUILD' | ForEach-Object { Write-Output $_.Line }
if ($code -ne 0) { Write-Output "BUILD FAILED (exit $code)"; exit 1 }

$exe = Join-Path $root 'Builds/Windows/Peron.exe'
if (-not (Test-Path $exe)) { Write-Output "BUILD FAILED: $exe yok"; exit 1 }
$allOk = $true
# Oynanış duman testleri grafik aygıtıyla çalışır (görüntü + kare süresi); simülasyon testleri -nographics.
foreach ($smoke in @(@(), @('istanbul'), @('ankara'), @('izmir'), @('play', 'istanbul'), @('play', 'ankara'), @('play', 'izmir'), @('play', 'istanbul', 'today'), @('play', 'ankara', 'today'), @('play', 'izmir', 'today'), @('save', 'istanbul'), @('career', 'istanbul'), @('tutorial', 'istanbul'), @('night', 'istanbul'), @('ui', 'tr'), @('ui', 'en'))) {
    $name = if ($smoke.Count) { $smoke -join '-' } else { 'sabit' }
    $smokeLog = Join-Path $root "Logs/smoke-$name.log"
    if (Test-Path $smokeLog) { Remove-Item $smokeLog }
    if ($smoke.Count -and $smoke[0] -eq 'ui') {
        $shotDir = Join-Path $root 'Logs/shots'
        $argList = @('-batchmode', '-smoketest') + $smoke + @('-shotdir', "`"$shotDir`"", '-screen-width', '1920', '-screen-height', '1080', '-logFile', "`"$smokeLog`"")
    } elseif ($smoke.Count -and ($smoke[0] -eq 'play' -or $smoke[0] -eq 'career' -or $smoke[0] -eq 'tutorial' -or $smoke[0] -eq 'night')) {
        $shot = Join-Path $root "Logs/shots/$name.png"
        $argList = @('-batchmode', '-smoketest') + $smoke + @('-shot', "`"$shot`"", '-logFile', "`"$smokeLog`"")
    } else {
        $argList = @('-batchmode', '-nographics', '-smoketest') + $smoke + @('-logFile', "`"$smokeLog`"")
    }
    $p = Start-Process -FilePath $exe -ArgumentList $argList -PassThru
    # Takılan bir duman testi betiği sonsuza dek bekletmesin: 5 dakika sonra öldürülür ve başarısız sayılır.
    $timedOut = -not $p.WaitForExit(300000)
    if ($timedOut) { try { $p.Kill() } catch {} ; Write-Output "SMOKE[$name] TIMEOUT (300 s)" }
    $ok = (-not $timedOut) -and (Test-Path $smokeLog) -and (Select-String -Path $smokeLog -Pattern 'PERON_SMOKE_OK|PERON_UI_OK' -Quiet)
    if (Test-Path $smokeLog) { Select-String -Path $smokeLog -Pattern 'PERON_SMOKE|PERON_UI' | ForEach-Object { Write-Output $_.Line } }
    Write-Output "SMOKE[$name] exit=$($p.ExitCode) ok=$ok"
    if (-not ($ok -and $p.ExitCode -eq 0)) { $allOk = $false }
}
if ($allOk) { exit 0 } else { exit 1 }
