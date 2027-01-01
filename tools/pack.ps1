# Builds the installer, its SHA-256 and shint.json in artifacts/release.
# -IsBuilt: artifacts/ShintView is already there, for example signed since.
param(
    [string] $Version = (dotnet msbuild (Join-Path $PSScriptRoot '../Directory.Build.props') -getProperty:Version),
    [string] $Output = 'artifacts/release',
    [switch] $IsBuilt)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if (-not $IsBuilt) { & (Join-Path $PSScriptRoot 'build.ps1') -Version $Version }

dotnet tool restore
dotnet vpk pack --packId ShintView --packVersion $Version --packDir artifacts/ShintView --mainExe ShintView.exe --packTitle ShintView --packAuthors VortexLabs-Arts --icon src/ShintView.App/ShintView.ico --splashImage src/ShintView.App/Installer.png --splashProgressColor '#1B1E22' --runtime win-x64 --noPortable --delta None --outputDir $Output
Rename-Item "$Output/ShintView-win-Setup.exe" ShintView-Setup.exe
& (Join-Path $PSScriptRoot 'describe.ps1') -Version $Version -Output $Output
