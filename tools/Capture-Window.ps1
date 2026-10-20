# Captures the MAVC-NG window to a PNG file, so the UI can be inspected without running it by hand.
#
#   powershell -ExecutionPolicy Bypass -File tools\Capture-Window.ps1 -Out capture.png
#
# Starts the app if it is not running, waits for its window, saves a screenshot and returns.
param(
    [string]$Out = "mavc-ng-window.png",
    [int]$WaitSeconds = 6,
    [switch]$NoStart
)

Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Win32Capture {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$root = Split-Path -Parent $PSScriptRoot
if (-not $NoStart -and -not (Get-Process -Name MavcNg -ErrorAction SilentlyContinue)) {
    $exe = Join-Path $root "app\src\MavcNg.App\bin\Debug\net10.0-windows\MavcNg.exe"
    if (-not (Test-Path $exe)) { throw "Build the app first: dotnet build app\MavcNg.sln" }
    Start-Process -FilePath $exe
    Start-Sleep -Seconds $WaitSeconds
}

$proc = Get-Process -Name MavcNg -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { throw "MAVC-NG has no visible window" }

$rect = New-Object Win32Capture+RECT
[void][Win32Capture]::GetWindowRect($proc.MainWindowHandle, [ref]$rect)
$w = $rect.Right - $rect.Left
$h = $rect.Bottom - $rect.Top

$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
[void][Win32Capture]::PrintWindow($proc.MainWindowHandle, $hdc, 2)  # 2 = PW_RENDERFULLCONTENT
$g.ReleaseHdc($hdc)

$path = if ([IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path (Get-Location) $Out }
$bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"saved $path ($w x $h)"
