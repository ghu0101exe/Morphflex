[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [Parameter(Mandatory)][string]$Version,
    [string]$SnapshotId, [string]$ReleaseRoot = 'D:\Morphflex_Backup\releases',
    [string]$BuildRoot = 'D:\Morphflex_Data\development-cache\publish',
    [switch]$IncludeTrayBridge, [switch]$IncludeNativeTray)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$') { throw 'Invalid release version.' }
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$releaseId = "$Version-$stamp"
$release = Join-Path $ReleaseRoot $releaseId
$payload = Join-Path $release 'Morphflex-win-x64'
$buildOutput = Join-Path $BuildRoot $releaseId
New-Item -ItemType Directory -Path $payload -Force | Out-Null

$projects = @('Morphflex.App', 'Morphflex.Launcher')
if ($IncludeTrayBridge -or $IncludeNativeTray) { $projects += 'Morphflex.TrayBridge' }
foreach ($project in $projects) {
    & $Dotnet publish (Join-Path $root "src/$project") -o $payload -c Release --self-contained false `
        --artifacts-path $buildOutput --disable-build-servers "-p:Version=$Version" "-p:InformationalVersion=$releaseId" -p:DebugType=None
    if ($LASTEXITCODE -ne 0) { throw "Publishing $project failed with exit code $LASTEXITCODE." }
}

if ($IncludeNativeTray) {
    $trayBuild = Join-Path $buildOutput 'native-tray'
    & (Join-Path $PSScriptRoot 'Build-NativeTray.ps1') -OutputDirectory $trayBuild | Out-Host
    Copy-Item -LiteralPath (Join-Path $trayBuild 'Morphflex.Tray.exe') -Destination $payload
    Copy-Item -LiteralPath (Join-Path $root 'src/Morphflex.Tray/vendor/LICENSE') -Destination (Join-Path $payload 'LICENSE-PicoJSON.txt')
}

$iconFolder = Join-Path $payload 'assets'
New-Item -ItemType Directory -Path $iconFolder | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'assets/icons/Morphflex.ico') -Destination $iconFolder
Copy-Item -LiteralPath (Join-Path $root 'Morphflex-logo.png') -Destination $iconFolder
Copy-Item -LiteralPath (Join-Path $root 'docs/user-guide/INSTALLATION.md') -Destination (Join-Path $payload 'INSTALLATION.md')
Copy-Item -LiteralPath (Join-Path $root 'docs/user-guide/QUICK_START.md') -Destination (Join-Path $payload 'QUICK_START.md')
Copy-Item -LiteralPath (Join-Path $root 'docs/KNOWN_LIMITATIONS.md') -Destination (Join-Path $payload 'KNOWN_LIMITATIONS.md')
Copy-Item -LiteralPath (Join-Path $root 'CHANGELOG.md') -Destination (Join-Path $release 'RELEASE_NOTES.md')
Copy-Item -LiteralPath (Join-Path $root 'CHANGELOG.md') -Destination (Join-Path $payload 'RELEASE_NOTES.md')

$zip = Join-Path $release 'Morphflex-win-x64.zip'
Compress-Archive -LiteralPath $payload -DestinationPath $zip -CompressionLevel Optimal
$entries = @(Get-ChildItem -LiteralPath $payload -File -Recurse | Sort-Object FullName | ForEach-Object {
    [ordered]@{
        path = [IO.Path]::GetRelativePath($payload, $_.FullName).Replace('\', '/')
        size = $_.Length
        sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
$archive = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[ordered]@{
    version = $Version
    releaseId = $releaseId
    sourceSnapshotId = $SnapshotId
    platform = 'win-x64'
    runtime = '.NET 10 Desktop Runtime x64'
    deployment = 'framework-dependent'
    signed = $false
    builtAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
    archiveSha256 = $archive
    files = $entries
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $release 'RELEASE_MANIFEST.json') -Encoding utf8
"$archive  Morphflex-win-x64.zip" | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
Get-Item -LiteralPath $zip | Select-Object FullName, Length
