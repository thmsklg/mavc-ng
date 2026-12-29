# Runs every check before a commit: formatting, build, unit tests, speed budgets and the startup time.
#
#   powershell -ExecutionPolicy Bypass -File tools\Check.ps1          # check only
#   powershell -ExecutionPolicy Bypass -File tools\Check.ps1 -Fix     # format the files first, then check
#
# Needs the .NET 10 SDK and Node.js (for Prettier). The installed MAVC-NG can stay open: the startup test runs beside it.
param(
    [switch]$Fix
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$sln = Join-Path $root "app\MavcNg.sln"
$failed = @()

Push-Location $root
try {
    if ($Fix) {
        Write-Host "Formatting..."
        npx --yes prettier@3.10.3 --write "**/*.{md,json,yml,yaml,html}" | Out-Null
        dotnet format $sln whitespace | Out-Host
    }

    Write-Host "Checking Markdown, JSON and YAML formatting (Prettier)..."
    npx --yes prettier@3.10.3 --check "**/*.{md,json,yml,yaml,html}" | Out-Host
    if ($LASTEXITCODE -ne 0) { $failed += "Prettier (run with -Fix)" }

    Write-Host "Checking C# formatting (dotnet format)..."
    dotnet format $sln whitespace --verify-no-changes | Out-Host
    if ($LASTEXITCODE -ne 0) { $failed += "dotnet format (run with -Fix)" }

    Write-Host "Building and testing (unit tests, speed budgets, startup time)..."
    dotnet test $sln -c Debug -nologo | Out-Host
    if ($LASTEXITCODE -ne 0) { $failed += "tests" }
}
finally {
    Pop-Location
}

if ($failed.Count -gt 0) {
    Write-Host "Failed: $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host "All checks passed." -ForegroundColor Green
