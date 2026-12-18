# Sestaví instalátor Instalator\GlukoWidget-Setup.exe (jeden soubor včetně .NET 10).
# Spuštění: .\build-installer.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'publish_tmp'

dotnet publish (Join-Path $root 'GlukoWidget\GlukoWidget.csproj') -c Release -r win-x64 -o $out
if ($LASTEXITCODE -ne 0) { throw 'Sestavení selhalo.' }

New-Item -ItemType Directory -Force (Join-Path $root 'Instalator') | Out-Null
Move-Item -Force (Join-Path $out 'GlukoWidget.exe') (Join-Path $root 'Instalator\GlukoWidget-Setup.exe')
Remove-Item -Recurse -Force $out
Write-Host 'Hotovo: Instalator\GlukoWidget-Setup.exe'
