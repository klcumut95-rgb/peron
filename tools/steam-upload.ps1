# SteamPipe yüklemesi: Builds/Windows içeriğini verilen App/Depot'a yükler. Yalnız kullanıcı çalıştırır.
# Örnek: tools\steam-upload.ps1 -AppId 1234560 -DepotId 1234561 -User hesabim -SteamCmd C:\steamcmd\steamcmd.exe -Preview
param(
    [Parameter(Mandatory = $true)][uint32]$AppId,
    [Parameter(Mandatory = $true)][uint32]$DepotId,
    [Parameter(Mandatory = $true)][string]$User,
    [string]$SteamCmd = 'steamcmd',
    [switch]$Preview
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$content = Join-Path $root 'Builds/Windows'
if (-not (Test-Path (Join-Path $content 'Peron.exe'))) { throw "Önce build alın: tools\build-windows.ps1 ($content\Peron.exe yok)" }
if (Test-Path (Join-Path $content 'steam_appid.txt')) { Write-Output 'Not: steam_appid.txt yüklenmez (depot dışlaması).' }

$version = (Select-String -Path (Join-Path $root 'ProjectSettings/ProjectSettings.asset') -Pattern '^\s*bundleVersion:\s*(\S+)').Matches[0].Groups[1].Value
$out = Join-Path $root 'Builds/steam'
New-Item -ItemType Directory -Force $out | Out-Null
$vals = @{
    '{{APP_ID}}' = "$AppId"; '{{DEPOT_ID}}' = "$DepotId"; '{{VERSION}}' = $version
    '{{PREVIEW}}' = $(if ($Preview) { '1' } else { '0' })
    '{{CONTENT_ROOT}}' = $content; '{{BUILD_OUTPUT}}' = (Join-Path $out 'output')
}
function Expand-Template($name, $dest) {
    $t = Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "steam/$name")
    foreach ($k in $vals.Keys) { $t = $t.Replace($k, $vals[$k]) }
    [IO.File]::WriteAllText($dest, $t, (New-Object Text.UTF8Encoding($false)))   # VDF: BOM'suz
}
$app = Join-Path $out "app_build_$AppId.vdf"
Expand-Template 'app_build.vdf.template' $app
Expand-Template 'depot_build.vdf.template' (Join-Path $out "depot_build_$DepotId.vdf")
Write-Output "Peron $version → App $AppId / Depot $DepotId (preview=$($vals['{{PREVIEW}}']))"
# steamcmd'nin çıkış kodu güvenilmez (kendini güncelleyince sıfır dışı, bazen hatada 0): çıktıdaki başarı satırına bakılır.
$log = & $SteamCmd +login $User +run_app_build $app +quit 2>&1 | Tee-Object -Variable lines
if ($lines -match 'Successfully finished AppID') { Write-Output 'YÜKLEME OK'; exit 0 }
Write-Output "YÜKLEME BAŞARISIZ (steamcmd çıkış kodu $LASTEXITCODE); ayrıntı: $(Join-Path $out 'output')"
exit 1
