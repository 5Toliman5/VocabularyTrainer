# Builds the unsigned Desktop setup and the update files into one folder. Publishing them is a separate step.
param(
	[string]$Version,
	[string]$ApiUrl,
	[string]$UpdateSource,
	[string]$OutputDirectory = (Join-Path $PSScriptRoot "../../artifacts/desktop-installer")
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$project = Join-Path $repo "src/clients/windows/VocabularyTrainer.Desktop/VocabularyTrainer.Desktop.csproj"
if (-not $Version) {
	[xml]$xml = Get-Content -LiteralPath $project -Raw
	$Version = [string]$xml.Project.PropertyGroup.Version
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "A version is three numbers: $Version" }

$stage = Join-Path $repo ("artifacts/desktop-build/" + [guid]::NewGuid().ToString("N"))
& dotnet publish $project -c Release -r win-x64 --self-contained true -o $stage "-p:Version=$Version"
if ($LASTEXITCODE) { throw "dotnet publish failed." }

$settingsPath = Join-Path $stage "appsettings.json"
$settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
if ($ApiUrl) { $settings.ApiBaseUrl = $ApiUrl }
if ($UpdateSource) { $settings.UpdateSource = $UpdateSource }
$settings | ConvertTo-Json | Set-Content -LiteralPath $settingsPath

Push-Location $repo
try {
	& dotnet tool restore
	if ($LASTEXITCODE) { throw "dotnet tool restore failed." }

	# Not "VocabularyTrainer": the program goes to %LOCALAPPDATA%\<packId>, uninstalling deletes that folder,
	# and %LOCALAPPDATA%\VocabularyTrainer holds the words of the local mode.
	& dotnet vpk pack --packId VocabularyClub --packTitle "Vocabulary Trainer" --packVersion $Version `
		--packDir $stage --mainExe VocabularyTrainer.Desktop.exe --outputDir $OutputDirectory `
		--icon (Join-Path $repo "src/clients/app/VocabularyTrainer.Ui/Assets/icon.ico")
	if ($LASTEXITCODE) { throw "vpk pack failed." }
}
finally {
	Pop-Location
	Remove-Item -LiteralPath $stage -Recurse -Force
}
