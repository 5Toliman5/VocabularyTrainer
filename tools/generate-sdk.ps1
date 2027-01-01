param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot '../artifacts/sdk'),
    [switch] $SkipExport
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$schema = Join-Path $root 'openapi-v1.json'

if (!$SkipExport) {
    dotnet run --project (Join-Path $root 'src/server/VocabularyTrainer.Api') --no-launch-profile -- --export-openapi $schema
    if ($LASTEXITCODE) { throw 'OpenAPI export failed.' }
}

npx --yes openapi-typescript-codegen@0.29.0 --input $schema --output $OutputDirectory --client fetch --useOptions --name VocabularyTrainerClient
if ($LASTEXITCODE) { throw 'SDK generation failed.' }
