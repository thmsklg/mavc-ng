# Builds the two files of a release, self-contained: the installer, and the zip the in-app updater downloads.
#
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1            # build dist\MAVC-NG-Setup.exe and dist\MAVC-NG-win-x64.zip
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1 -Install   # also install it, as a user would get it
#   powershell -ExecutionPolicy Bypass -File tools\Package.ps1 -Version 2.1.0   # build a release (the release workflow does this)
#
# The installer is made with Inno Setup 6: winget install JRSoftware.InnoSetup
param(
    [switch]$Install,
    # Sets the version of the built program (for a release: the tag without the v, for example 2.1.0). Default: the csproj version.
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root "dist"
$publish = Join-Path $dist "publish"
$zip = Join-Path $dist "MAVC-NG-win-x64.zip"
$setup = Join-Path $dist "MAVC-NG-Setup.exe"

$compiler = "$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles |
    ForEach-Object { Join-Path $_ "Inno Setup 6\ISCC.exe" } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) { throw "Inno Setup 6 is missing. Install it with: winget install JRSoftware.InnoSetup" }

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

# The version as the app shows it; the build adds the commit after a plus.
$built = (Get-Item (Join-Path $publish "MavcNg.exe")).VersionInfo.ProductVersion.Split("+")[0]
& $compiler /Qp "/DVersion=$built" "/DFiles=$publish" "/DOutput=$dist" (Join-Path $PSScriptRoot "Installer.iss") | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Building the installer failed" }
Write-Host "Installer: $setup"

if ($Install) {
    # Stop a running copy first, so its files can be replaced.
    Get-Process -Name "MavcNg" -ErrorAction SilentlyContinue | Stop-Process -Force
    $run = Start-Process -FilePath $setup -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES" -Wait -PassThru
    if ($run.ExitCode -ne 0) { throw "The installer failed ($($run.ExitCode))" }
    Write-Host "Installed. Start MAVC-NG from the Start menu."
}
