# Builds the installer, its SHA-256 and shint.json in artifacts/release.
param(
    [string] $Version = (dotnet msbuild (Join-Path $PSScriptRoot '../Directory.Build.props') -getProperty:Version),
    [string] $Output = 'artifacts/release')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
& (Join-Path $PSScriptRoot 'build.ps1') -Version $Version

dotnet tool restore
dotnet vpk pack --packId ShintView --packVersion $Version --packDir artifacts/ShintView --mainExe ShintView.exe --packTitle ShintView --packAuthors VortexLabs-Arts --icon src/ShintView.App/ShintView.ico --splashImage src/ShintView.App/Installer.png --splashProgressColor '#1B1E22' --runtime win-x64 --noPortable --delta None --outputDir $Output
Rename-Item "$Output/ShintView-win-Setup.exe" ShintView-Setup.exe
$fingerprint = (Get-FileHash "$Output/ShintView-Setup.exe" -Algorithm SHA256).Hash.ToLowerInvariant()
"$fingerprint  ShintView-Setup.exe" | Set-Content "$Output/ShintView-Setup.exe.sha256"
[ordered]@{
    name = 'ShintView'
    version = $Version
    url = "https://github.com/VortexLabs-Arts/ShintView/releases/download/v$Version/ShintView-Setup.exe"
    sha256 = $fingerprint
} | ConvertTo-Json | Set-Content "$Output/shint.json"
Get-ChildItem $Output | Format-Table Name, Length
Get-Content "$Output/shint.json"
