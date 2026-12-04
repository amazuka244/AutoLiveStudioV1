# Auto Live Studio V1 - manual database backup (G8-05)
# Copies %LOCALAPPDATA%\AutoLiveStudio\autolive.db to a timestamped file.
#   powershell -ExecutionPolicy Bypass -File scripts\backup-database.ps1 [-DestinationFolder D:\Backup]
param([string]$DestinationFolder = "$env:USERPROFILE\Documents\AutoLiveStudio-Backups")
$ErrorActionPreference = "Stop"
$db = Join-Path $env:LOCALAPPDATA "AutoLiveStudio\autolive.db"
if (-not (Test-Path $db)) { throw "Database not found: $db (run the app once first)." }
New-Item -ItemType Directory -Force -Path $DestinationFolder | Out-Null
$dest = Join-Path $DestinationFolder ("autolive-backup-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".db")
Copy-Item $db $dest
Write-Host "Backup saved: $dest"
