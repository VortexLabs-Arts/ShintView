# Builds the final application in artifacts/ShintView: the scanner first, then ShintView, which knows its fingerprint.
# -Scanner: a scanner already built, for example signed since.
param(
    [string] $Version = (dotnet msbuild (Join-Path $PSScriptRoot '../Directory.Build.props') -getProperty:Version),
    [string] $Scanner)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Join-Path $PSScriptRoot '..')

if (-not $Scanner) {
    dotnet publish src/ShintView.Scanner -c Release "-p:Version=$Version" -o artifacts/scanner
    $Scanner = 'artifacts/scanner/ShintView.Scanner.exe'
}
$fingerprint = (Get-FileHash $Scanner -Algorithm SHA256).Hash

if (Test-Path artifacts/ShintView) { Remove-Item artifacts/ShintView -Recurse }
dotnet publish src/ShintView.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:DebugType=none "-p:Version=$Version" "-p:ScannerFingerprint=$fingerprint" -o artifacts/ShintView
Copy-Item $Scanner, LICENSE, THIRD_PARTY_NOTICES.md artifacts/ShintView
$runtime = dotnet msbuild src/ShintView.App -getProperty:BundledNETCoreAppPackageVersion
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages: '
Copy-Item "$packages/microsoft.netcore.app.runtime.win-x64/$runtime/THIRD-PARTY-NOTICES.TXT" artifacts/ShintView/DOTNET_NOTICES.txt
Remove-Item artifacts/ShintView/*.pdb
Get-ChildItem artifacts/ShintView -Recurse -File | Measure-Object Length -Sum | ForEach-Object { "{0} files, {1:N0} MB" -f $_.Count, ($_.Sum / 1MB) }
