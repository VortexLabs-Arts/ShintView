# Builds the final application in artifacts/ShintView: the scanner first, then ShintView, which knows its fingerprint.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Join-Path $PSScriptRoot '..')

dotnet publish src/ShintView.Scanner -c Release -o artifacts/scanner
$scanner = 'artifacts/scanner/ShintView.Scanner.exe'
$fingerprint = (Get-FileHash $scanner -Algorithm SHA256).Hash

dotnet publish src/ShintView.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:DebugType=none "-p:ScannerFingerprint=$fingerprint" -o artifacts/ShintView
Copy-Item $scanner artifacts/ShintView
Remove-Item artifacts/ShintView/*.pdb
Get-ChildItem artifacts/ShintView -Recurse -File | Measure-Object Length -Sum | ForEach-Object { "{0} files, {1:N0} MB" -f $_.Count, ($_.Sum / 1MB) }
