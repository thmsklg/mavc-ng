# Builds the knob box firmware and merges it into the single image the app flashes.
#
#   powershell -ExecutionPolicy Bypass -File tools\Build-Firmware.ps1
#
# Needs PlatformIO (pio). Writes app\src\MavcNg.App\Firmware\mavc-ng-esp32.bin, which the app ships and
# writes to the board at address 0x0 from Settings > Hardware > Firmware.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$firmware = Join-Path $root "firmware"
$out = Join-Path $root "app\src\MavcNg.App\Firmware\mavc-ng-esp32.bin"

Write-Host "Building the firmware..."
pio run -d $firmware -e esp32 | Out-Host
if ($LASTEXITCODE -ne 0) { throw "pio run failed" }

# PlatformIO knows where each part goes: bootloader, partition table, boot_app0, then the application.
$meta = (pio project metadata -d $firmware -e esp32 --json-output | ConvertFrom-Json).esp32
$parts = @()
foreach ($image in $meta.extra.flash_images) { $parts += $image.offset; $parts += $image.path }
$parts += $meta.extra.application_offset
$parts += Join-Path $firmware ".pio\build\esp32\firmware.bin"

New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
Write-Host "Merging into one image..."
pio pkg exec -p tool-esptoolpy -- esptool.py --chip esp32 merge_bin -o $out `
    --flash_mode keep --flash_freq keep --flash_size keep @parts | Out-Host
if ($LASTEXITCODE -ne 0) { throw "merge_bin failed" }
Write-Host "Firmware image: $out ($((Get-Item $out).Length) bytes)"
