# Writes the SHA-256 of the installer and shint.json next to it.
param([Parameter(Mandatory)][string] $Version, [string] $Output = 'artifacts/release')
$ErrorActionPreference = 'Stop'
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
