[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [string]$InstallRoot = 'D:\Morphflex_App',
    [string]$BackupRoot = 'D:\Morphflex_Backup'
)

$ErrorActionPreference = 'Stop'
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$destination = [IO.Path]::GetFullPath($InstallRoot).TrimEnd('\')
$backup = (Resolve-Path -LiteralPath $BackupRoot).Path
if ([IO.Path]::GetPathRoot($destination) -ne [IO.Path]::GetPathRoot($backup) -or
    $destination -eq [IO.Path]::GetPathRoot($destination).TrimEnd('\') -or
    $destination.StartsWith($backup + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose a separate application directory on the same volume as the rollback directory.'
}
if (!(Get-Acl -LiteralPath $backup).AreAccessRulesProtected) { throw 'Use a protected local backup root.' }
if ((Get-Item -LiteralPath $backup -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
    (Get-Item -LiteralPath (Split-Path -Parent $destination) -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
    throw 'Installation and rollback must use direct local paths.'
}
if ((Test-Path -LiteralPath $destination) -and ((Get-Item -LiteralPath $destination -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint))) {
    throw 'The current application directory is a reparse point.'
}

function Assert-Stopped {
    $installed = @(Get-Process -Name 'Morphflex','Morphflex.Tray','Morphflex.TrayBridge','Morphflex.Launcher' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($destination + '\',[StringComparison]::OrdinalIgnoreCase) })
    if ($installed.Count) { throw 'Close the installed Dashboard and Tray before updating. Active provider jobs may remain open.' }
}

Assert-Stopped
$manifestPath = Join-Path (Split-Path -Parent $archivePath) 'RELEASE_MANIFEST.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$' -or
    (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne $manifest.archiveSha256) {
    throw 'Release archive checksum or manifest version is invalid.'
}
$stamp=[DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$stage = Join-Path $backup "install-staging\$stamp"
$null = New-Item -ItemType Directory -Path $stage -Force
$payload = Join-Path $stage 'Morphflex-win-x64'
Add-Type -AssemblyName System.IO.Compression
$zip = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $zip.Entries) {
        $relative = $entry.FullName.Replace('\','/').TrimEnd('/')
        if (!$relative.StartsWith('Morphflex-win-x64/',[StringComparison]::Ordinal) -and $relative -ne 'Morphflex-win-x64') {
            throw 'The archive contains a path outside the expected payload.'
        }
        if (($relative.Split('/') | Where-Object { $_ -in '', '.', '..' -or $_.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0 }) -or
            !$seen.Add($relative)) { throw 'The archive contains an unsafe or duplicate path.' }
    }
} finally { $zip.Dispose() }
Expand-Archive -LiteralPath $archivePath -DestinationPath $stage
$actual = @(Get-ChildItem -LiteralPath $payload -File -Recurse -Force | ForEach-Object {[IO.Path]::GetRelativePath($payload,$_.FullName).Replace('\','/')})
if (@(Compare-Object @($manifest.files.path) $actual -CaseSensitive).Count) { throw 'Payload inventory differs from its manifest.' }
foreach ($file in $manifest.files) {
    $path = Join-Path $payload $file.path
    if ((Get-Item -LiteralPath $path).Length -ne $file.size -or (Get-FileHash -LiteralPath $path).Hash -ne $file.sha256) {
        throw "Payload verification failed for $($file.path)."
    }
}
foreach ($name in 'Morphflex.exe','Morphflex.Tray.exe','Morphflex.Launcher.exe','Morphflex.TrayBridge.exe','assets/Morphflex.ico') {
    if ($name -notin $actual) { throw "The stable installation requires $name." }
}
Copy-Item -LiteralPath $manifestPath -Destination $payload
Assert-Stopped
$rollback = $null
if (Test-Path -LiteralPath $destination) {
    if (@(Get-ChildItem -LiteralPath $destination -Force).Count -and !(Test-Path -LiteralPath (Join-Path $destination 'RELEASE_MANIFEST.json'))) {
        throw 'The existing directory lacks a MORPHFLEX installation manifest.'
    }
    $rollback = Join-Path $backup "rollbacks\install-$stamp"
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $rollback) -Force
    [IO.Directory]::Move($destination,$rollback)
}
try {
    [IO.Directory]::Move($payload,$destination)
    if (!(Test-Path -LiteralPath (Join-Path $destination 'Morphflex.exe'))) { throw 'The installed executable is unavailable.' }
} catch {
    if ($rollback -and !(Test-Path -LiteralPath $destination)) { [IO.Directory]::Move($rollback,$destination) }
    throw
}
[pscustomobject]@{Version=$manifest.version;ReleaseId=$manifest.releaseId;Executable=(Join-Path $destination 'Morphflex.exe');Rollback=$rollback;VerifiedFiles=$actual.Count}
