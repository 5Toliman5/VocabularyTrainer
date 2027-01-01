#Requires -RunAsAdministrator
param([string]$DeployPath = 'C:\inetpub\VocabularyTrainerApi')
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $DeployPath -PathType Container)) { throw "API directory not found: $DeployPath" }
$identity = [Security.Principal.WindowsIdentity]::GetCurrent().Name
& icacls.exe $DeployPath /grant "${identity}:(OI)(CI)M"
if ($LASTEXITCODE -ne 0) { throw 'Could not grant API deployment access.' }
Write-Host "Deployment access granted to $identity for $DeployPath."
