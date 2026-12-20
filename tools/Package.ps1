# Builds a self-contained MAVC-NG package and, optionally, installs it for the current user.
#
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1            # build dist\MAVC-NG-win-x64.zip
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1 -Install   # also install and add a Start Menu entry
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1 -Version 2.1.0   # build a release (the release workflow does this)
#
# Installs to %LOCALAPPDATA%\Programs\MAVC-NG. No administrator rights are needed.
param(
    [switch]$Install,
    # Sets the version of the built program (for a release: the tag without the v, for example 2.1.0). Default: the csproj version.
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $root "dist\publish"
$zip = Join-Path $root "dist\MAVC-NG-win-x64.zip"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\MAVC-NG"
$exeName = "MavcNg.exe"

Write-Host "Publishing (self-contained, win-x64)..."
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
$versionArgs = @()
if ($Version) { $versionArgs = @("-p:Version=$Version") }
dotnet publish (Join-Path $root "app\src\MavcNg.App\MavcNg.App.csproj") -c Release -r win-x64 `
    --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=true @versionArgs -o $publish | Out-Host
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path (Join-Path $publish "*") -DestinationPath $zip
# The checksum the in-app updater compares the download against.
$hash = (Get-FileHash -Algorithm SHA256 $zip).Hash
"$hash  MAVC-NG-win-x64.zip" | Set-Content -Encoding ascii "$zip.sha256"
Write-Host "Package: $zip"
Write-Host "SHA-256: $hash"

if ($Install) {
    # Stop a running copy first, so its files can be replaced.
    Get-Process -Name "MavcNg" -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    if (Test-Path $installDir) { Remove-Item -Recurse -Force $installDir }
    New-Item -ItemType Directory -Force -Path $installDir | Out-Null
    Copy-Item -Path (Join-Path $publish "*") -Destination $installDir -Recurse -Force

    $exe = Join-Path $installDir $exeName
    $startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
    $shortcut = Join-Path $startMenu "MAVC-NG.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut($shortcut)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $installDir
    $link.IconLocation = "$exe,0"
    $link.Description = "MAVC-NG knob mixer"
    $link.Save()

    Write-Host "Installed to $installDir"
    Write-Host "Start Menu entry: $shortcut"
    Write-Host "Start it from the Start Menu, or run: $exe"
}
