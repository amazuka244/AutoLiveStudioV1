# Auto Live Studio V1 - Release build + publish (G8-01, G8-09)
# Run on Windows with .NET 8 SDK installed:
#   powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "publish\AutoLiveStudioV1"

Write-Host "== Restore =="
dotnet restore (Join-Path $root "AutoLiveStudioV1.csproj")

Write-Host "== Build Release =="
dotnet build (Join-Path $root "AutoLiveStudioV1.csproj") -c Release --no-restore

Write-Host "== Publish (framework-dependent, win-x64) =="
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root "AutoLiveStudioV1.csproj") -c Release -r win-x64 --self-contained false -o $out

Write-Host "Done. Publish folder: $out"
Write-Host "Next (G8-10): copy this folder to a clean Windows machine, install .NET 8 Desktop Runtime + OBS, and run AutoLiveStudioV1.exe."
