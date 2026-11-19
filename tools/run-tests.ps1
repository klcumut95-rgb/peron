# EditMode tests. Exit code: 0 = hepsi geçti, 2 = başarısız test, diğer = derleme/çalıştırma hatası.
param([string]$Filter = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'unity.ps1')
$root = Split-Path -Parent $PSScriptRoot
$xml = Join-Path $root 'TestResults\editmode.xml'
if (Test-Path $xml) { Remove-Item $xml }
# Not: -runTests ile -quit birlikte KULLANILMAZ.
$uArgs = @('-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$xml`"")
if ($Filter) { $uArgs += @('-testFilter', $Filter) }
$code = Invoke-Unity -UnityArgs $uArgs -LogFile 'Logs/tests.log' 6>$null
if (Test-Path $xml) {
    [xml]$r = Get-Content $xml
    $run = $r.'test-run'
    Write-Output "TESTS total=$($run.total) passed=$($run.passed) failed=$($run.failed) skipped=$($run.skipped)"
    $r.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
        Write-Output "FAILED: $($_.fullname)"
        Write-Output "  $($_.failure.message.'#cdata-section')"
    }
} else {
    Write-Output "TESTS no-results (compile error?)"
    Select-String -Path (Join-Path $root 'Logs/tests.log') -Pattern 'error CS' | ForEach-Object { $_.Line } | Sort-Object -Unique | Select-Object -First 20 | ForEach-Object { Write-Output $_ }
}
Write-Output "EXIT=$code"
exit $code
