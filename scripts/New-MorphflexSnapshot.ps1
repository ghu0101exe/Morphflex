[CmdletBinding()]
param(
    [string]$Source = (Split-Path -Parent $PSScriptRoot),
    [string]$Destination = 'D:\Morphflex_Backup\snapshots',
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$')][string]$Version,
    [Parameter(Mandatory)][string]$Summary,
    [Parameter(Mandatory)][string]$TestStatus,
    [Parameter(Mandatory)][string]$KnownLimitations
)

$ErrorActionPreference = 'Stop'
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path
$targetRoot = [IO.Path]::GetFullPath($Destination)
if ($targetRoot.StartsWith($sourceRoot.TrimEnd('\') + '\',[StringComparison]::OrdinalIgnoreCase) -or $targetRoot -eq $sourceRoot) {
    throw 'Choose a snapshot destination outside the source tree.'
}
$timestamp = [DateTimeOffset]::UtcNow
$id = "$Version-$($timestamp.ToString('yyyyMMddTHHmmssfffZ'))"
$null = New-Item -ItemType Directory -Path $targetRoot -Force
$pending = Join-Path $targetRoot "$id.pending"
$final = Join-Path $targetRoot $id
$null = New-Item -ItemType Directory -Path $pending
$zipPath = Join-Path $pending 'source.zip'

function Get-SourceFiles([IO.DirectoryInfo]$Directory) {
    if ($Directory.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'A source directory is a reparse point.' }
    foreach ($entry in Get-ChildItem -LiteralPath $Directory.FullName -Force) {
        if ($entry.PSIsContainer) {
            if ($entry.Name -notin 'bin','obj','.git','.vs','.tooling','runtime','artifacts','TestResults','node_modules','__pycache__') {
                Get-SourceFiles $entry
            }
        } elseif (!$entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -and
            $entry.Name -notmatch '^(?:\.env.*|auth\.json|credentials\.json|cookies|login data|local state)$' -and
            $entry.Extension -in '.c','.cc','.cpp','.h','.hpp','.cs','.csproj','.xaml','.xml','.props','.targets','.sln',
                '.md','.txt','.json','.ps1','.py','.config','.toml','.ico','.png','.rc','.manifest','.yml','.yaml','') {
            $entry
        }
    }
}

$files = @(foreach ($name in '.agents','assets','docs','scripts','src','tests') {
    $item = Get-Item -LiteralPath (Join-Path $sourceRoot $name) -Force
    Get-SourceFiles $item
}) + @(foreach ($name in 'AGENTS.md','CHANGELOG.md','Directory.Build.props','Morphflex-logo.png','Morphflex.sln','NuGet.Config','README.md','.gitignore') {
    $path = Join-Path $sourceRoot $name
    if (Test-Path -LiteralPath $path -PathType Leaf) { Get-Item -LiteralPath $path -Force }
})
if (!$files.Count -or @($files | Where-Object {$_.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)}).Count) { throw 'Snapshot source inventory is invalid.' }

Add-Type -AssemblyName System.IO.Compression
$zip = [IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($file in $files | Sort-Object FullName){
        $relative=[IO.Path]::GetRelativePath($sourceRoot,$file.FullName).Replace('\','/')
        $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $zip.Dispose() }

$zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    if ($zip.Entries.Count -ne $files.Count) { throw 'Snapshot file count changed.' }
    $entries = @(foreach ($entry in $zip.Entries) {
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.ToLowerInvariant() }
        finally { $stream.Dispose() }
        $path = Join-Path $sourceRoot $entry.FullName
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) { throw "A source file changed during the snapshot: $($entry.FullName)" }
        [ordered]@{path=$entry.FullName;size=$entry.Length;sha256=$hash}
    })
} finally { $zip.Dispose() }

$checksum = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[ordered]@{snapshotId=$id;version=$Version;createdAtUtc=$timestamp.ToString('O');summary=$Summary;testStatus=$TestStatus;
    knownLimitations=$KnownLimitations;archive='source.zip';sha256=$checksum;files=$entries} |
    ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $pending 'SNAPSHOT_MANIFEST.json') -Encoding utf8
"$checksum  source.zip" | Set-Content -LiteralPath (Join-Path $pending 'SHA256SUMS.txt') -Encoding ascii
Move-Item -LiteralPath $pending -Destination $final
[pscustomobject]@{SnapshotId=$id;Path=$final;Sha256=$checksum;Files=$entries.Count}
