param(
    [string]$DeployPath = 'C:\inetpub\VocabularyTrainerApi',
    [string]$PublishedPath
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$destination = (Resolve-Path -LiteralPath $DeployPath).Path.TrimEnd('\')
if (-not $PublishedPath) {
    $PublishedPath = Join-Path $root ("artifacts\local-api-publish-" + [guid]::NewGuid().ToString('N'))
    $project = Join-Path $root 'src\server\VocabularyTrainer.Api'
    dotnet publish $project -c Release --no-restore --disable-build-servers -m:1 -o $PublishedPath
    if ($LASTEXITCODE -ne 0) { throw 'API publish failed; the running site was not changed.' }
}
$source = (Resolve-Path -LiteralPath $PublishedPath).Path.TrimEnd('\')
if (-not (Test-Path -LiteralPath (Join-Path $source 'VocabularyTrainer.Api.dll'))) { throw 'Published API DLL is missing.' }
if (-not (Test-Path -LiteralPath (Join-Path $destination 'web.config'))) { throw 'Existing IIS web.config is missing.' }
$offline = Join-Path $destination 'app_offline.htm'
if (Test-Path -LiteralPath $offline) { throw 'An existing app_offline.htm must be resolved before deploying.' }
$backup = Join-Path $root ("artifacts\local-api-backup-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $backup -Force | Out-Null
$changed = [Collections.Generic.List[object]]::new()
$success = $false
try {
    [IO.File]::WriteAllText($offline, 'Vocabulary Trainer API is updating.')
    $files = Get-ChildItem -LiteralPath $source -File -Recurse
    foreach ($file in $files) {
        $relative = [IO.Path]::GetRelativePath($source, $file.FullName)
        if ($relative -eq 'web.config' -or $relative -eq 'app_offline.htm') { continue }
        $target = [IO.Path]::GetFullPath((Join-Path $destination $relative))
        if (-not $target.StartsWith($destination + '\', [StringComparison]::OrdinalIgnoreCase)) { throw "Invalid deployment path: $relative" }
        if (Test-Path -LiteralPath $target -PathType Container) { throw "A directory blocks the deployment file: $relative" }
        $old = Join-Path $backup $relative
        $existed = Test-Path -LiteralPath $target -PathType Leaf
        if ($existed -and (Get-FileHash -LiteralPath $target).Hash -eq (Get-FileHash -LiteralPath $file.FullName).Hash) { continue }
        if ($existed) {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $old) | Out-Null
            Copy-Item -LiteralPath $target -Destination $old -Force
        }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        $changed.Add([pscustomobject]@{ Target = $target; Old = $old; Existed = $existed })
        $copied = $false
        for ($attempt = 0; $attempt -lt 30; $attempt++) {
            try { Copy-Item -LiteralPath $file.FullName -Destination $target -Force; $copied = $true; break }
            catch { if ($attempt -eq 29) { throw }; Start-Sleep -Seconds 1 }
        }
        if (-not $copied) { throw "Could not copy $relative" }
    }
    $success = $true
}
catch {
    $originalError = $_
    $rollbackFailed = $false
    for ($i = $changed.Count - 1; $i -ge 0; $i--) {
        $entry = $changed[$i]
        try {
            if ($entry.Existed) { Copy-Item -LiteralPath $entry.Old -Destination $entry.Target -Force }
            elseif (Test-Path -LiteralPath $entry.Target) { Remove-Item -LiteralPath $entry.Target -Force }
        }
        catch { $rollbackFailed = $true; Write-Warning "Could not restore $($entry.Target): $_" }
    }
    if (-not $rollbackFailed) { Remove-Item -LiteralPath $offline -Force }
    else { Write-Warning "API remains offline; restore files from $backup before removing $offline." }
    throw $originalError
}
if ($success) {
    Remove-Item -LiteralPath $offline -Force
    Write-Host "API deployed. Existing IIS configuration and secrets were retained. Backup: $backup"
}
