<#
.SYNOPSIS
  One-command build / test / package / deploy for the FF9 Archipelago mod.

.EXAMPLE
  .\scripts\dev.ps1                # build + test + package + verify
  .\scripts\dev.ps1 -Deploy        # ...and copy DLL + apworld into the game / Archipelago
  .\scripts\dev.ps1 -SkipTests     # faster iteration
#>
Param(
    [switch]$Deploy,
    [switch]$SkipTests,
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Final Fantasy IX",
    [string]$ApworldDir = "C:\ProgramData\Archipelago\custom_worlds"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

function Step($name, [scriptblock]$body) {
    Write-Host "`n=== $name ===" -ForegroundColor Cyan
    & $body
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $name" -ForegroundColor Red; exit 1 }
}

Step "Build client (Release)"  { dotnet build "client\Memoria.Archipelago.csproj" -c Release --nologo -v q }
Step "Build patcher (Release)" { dotnet build "tools\Patcher\Patcher.csproj" -c Release -f net472 --nologo -v q }

if (-not $SkipTests) {
    Step "Build C# tests" { dotnet build "tests\Memoria.Archipelago.Tests.csproj" -c Debug --nologo -v q }
    Step "Run C# tests"   { & ".\tests\bin\Debug\net472\Memoria.Archipelago.Tests.exe" }
    Step "Run Python world tests" { python -m unittest discover -s tests/world -p "test_*.py" }
}

Step "Build ff9.apworld"   { python scripts\package_apworld.py }
Step "Build mod zip"       { python scripts\build_mod_package.py }
Step "Verify package"      { python scripts\verify_package.py }

if ($Deploy) {
    Write-Host "`n=== Deploy ===" -ForegroundColor Cyan
    if (Get-Process -Name "FF9" -ErrorAction SilentlyContinue) {
        Write-Host "FF9 is running and locks the DLL. Close the game and re-run with -Deploy." -ForegroundColor Yellow
        exit 2
    }
    $managed = Join-Path $GameDir "x64\FF9_Data\Managed"
    Copy-Item -Force "client\bin\Release\net35\Memoria.Archipelago.dll" $managed
    Write-Host "Deployed DLL: $((Get-Item (Join-Path $managed 'Memoria.Archipelago.dll')).Length) bytes -> $managed" -ForegroundColor Green
    if (-not (Test-Path $ApworldDir)) { New-Item -ItemType Directory -Force $ApworldDir | Out-Null }
    Copy-Item -Force "dist\ff9.apworld" (Join-Path $ApworldDir "ff9.apworld")
    Write-Host "Deployed apworld -> $ApworldDir\ff9.apworld" -ForegroundColor Green
}

Write-Host "`nDone." -ForegroundColor Green
