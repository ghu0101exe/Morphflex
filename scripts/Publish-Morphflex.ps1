[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [string]$Version = '0.1.0', [switch]$IncludeTrayBridge)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$') { throw 'Invalid release version.' }
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')
$release = Join-Path $root "artifacts/release/$Version-$stamp"
$payload = Join-Path $release 'Morphflex-win-x64'
$buildOutput = Join-Path $root ".tooling/publish/$Version-$stamp"
New-Item -ItemType Directory -Path $payload -Force | Out-Null

$projects = @('Morphflex.App', 'Morphflex.Launcher')
if ($IncludeTrayBridge) { $projects += 'Morphflex.TrayBridge' }
foreach ($project in $projects) {
    & $Dotnet publish (Join-Path $root "src/$project") -o $payload -c Release --self-contained false `
        --artifacts-path $buildOutput --disable-build-servers "-p:Version=$Version" -p:DebugType=None
    if ($LASTEXITCODE -ne 0) { throw "Publishing $project failed with exit code $LASTEXITCODE." }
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
