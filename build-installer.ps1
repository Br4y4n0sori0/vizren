# Builds the UI, publishes a self-contained Vizren.exe and packs it into artifacts/installer/Vizren-<version>-x64.msi.
param([string] $Version = '1.0.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

npm --prefix ui ci
npm --prefix ui run build
if (Test-Path artifacts/publish) { Remove-Item artifacts/publish -Recurse -Force }
dotnet publish src/Cockpit.Host -c Release -r win-x64 --self-contained true -p:Version=$Version -o artifacts/publish
if ($LASTEXITCODE) { throw 'dotnet publish failed' }
dotnet build installer/Vizren.Installer.wixproj -c Release -p:ProductVersion=$Version
if ($LASTEXITCODE) { throw 'installer build failed' }
Get-Item "artifacts/installer/Vizren-$Version-x64.msi"
