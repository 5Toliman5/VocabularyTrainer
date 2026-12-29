param(
	[string]$InnoCompiler,
	[string]$OutputDirectory = (Join-Path $PSScriptRoot "../../artifacts/desktop-offline-installer")
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$project = Join-Path $repo "src/clients/windows/VocabularyTrainer.Desktop/VocabularyTrainer.Desktop.csproj"
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$version = [string]$projectXml.Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') { throw "Invalid Desktop project version: $version" }

if (-not $InnoCompiler) {
	$command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
	if ($command) { $InnoCompiler = $command.Source }
}
if (-not $InnoCompiler) {
	$candidates = @(
		(Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6/ISCC.exe"),
		(Join-Path $env:ProgramFiles "Inno Setup 6/ISCC.exe"),
		(Join-Path $env:ProgramFiles "Inno Setup 7/ISCC.exe"),
		(Join-Path $repo "artifacts/installer-tools/inno6/ISCC.exe")
	)
	$InnoCompiler = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (-not $InnoCompiler -or -not (Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) {
	throw "Inno Setup compiler not found. Install Inno Setup or pass -InnoCompiler <path to ISCC.exe>."
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$stage = Join-Path $repo ("artifacts/desktop-offline-build/" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null

& dotnet publish $project -c Release -r win-x64 --self-contained true -o $stage
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

New-Item -ItemType File -Path (Join-Path $stage "offline-only") | Out-Null
& $InnoCompiler "/DAppVersion=$version" "/DPublishDir=$stage" "/DOutputDir=$output" (Join-Path $PSScriptRoot "setup.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE." }

Write-Host "Installer: $(Join-Path $output "VocabularyTrainer-Offline-$version-win-x64-setup.exe")"
