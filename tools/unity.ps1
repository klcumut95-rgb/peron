# Ortak Unity çağırıcı.
# Kullanım: . tools/unity.ps1; $code = Invoke-Unity -UnityArgs @('-quit') -LogFile Logs/x.log
$script:UnityExe = 'C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe'
$script:ProjectRoot = Split-Path -Parent $PSScriptRoot

function Invoke-Unity {
    param([string[]]$UnityArgs = @(), [Parameter(Mandatory)][string]$LogFile, [switch]$Graphics)
    $log = if ([IO.Path]::IsPathRooted($LogFile)) { $LogFile } else { Join-Path $script:ProjectRoot $LogFile }
    New-Item -ItemType Directory -Force (Split-Path -Parent $log) | Out-Null
    $gfx = if ($Graphics) { @() } else { @('-nographics') }
    $all = @('-batchmode') + $gfx + @('-projectPath', "`"$script:ProjectRoot`"", '-logFile', "`"$log`"") + $UnityArgs
    $p = Start-Process -FilePath $script:UnityExe -ArgumentList $all -Wait -PassThru -NoNewWindow
    if (Test-Path $log) { Get-Content $log -Tail 40 | ForEach-Object { Write-Host $_ } }
    Write-Host "Unity exit code: $($p.ExitCode)"
    return $p.ExitCode
}
