# Runs a development copy of MAVC-NG next to the installed one.
#
#   powershell -ExecutionPolicy Bypass -File tools\Dev.ps1                # build and start the dev copy
#   powershell -ExecutionPolicy Bypass -File tools\Dev.ps1 -CopyConfig    # replace the dev settings with a fresh copy of your real ones
#
# The first time the dev copy starts it begins with a copy of your real settings by itself; -CopyConfig is for starting over.
#
# The dev copy has its own settings (Documents\MAVC-NG\config-dev.json), its own tray icon and window title "(dev)", and it
# never touches the Windows autostart entry, so the installed MAVC-NG can stay open. One thing is shared: the knob box's
# COM port. Only one copy can read it; the one that opened it first wins and the other says it is waiting. To test with the
# box, close the installed copy (tray icon > Exit); to test without it, just leave it running.
param(
    [switch]$CopyConfig
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$real = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "MAVC-NG\config.json"
$dev = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "MAVC-NG\config-dev.json"

if ($CopyConfig) {
    if (-not (Test-Path $real)) { throw "No settings to copy: $real does not exist." }
    New-Item -ItemType Directory -Force -Path (Split-Path $dev) | Out-Null
    Copy-Item -Force $real $dev
    Write-Host "Copied your settings to $dev"
}

# --dev is also assumed for a build folder; it is written out so the start line says what it does.
dotnet run --project (Join-Path $root "app\src\MavcNg.App\MavcNg.App.csproj") -c Debug -- --dev
