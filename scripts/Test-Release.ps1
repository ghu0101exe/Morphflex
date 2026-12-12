[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive, [string]$TestExecutable, [switch]$DailyUse)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$archive = (Resolve-Path -LiteralPath $Archive).Path
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$fixture = Join-Path $morphflexTestRoot ('release-smoke/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
$extracted = Join-Path $fixture 'extracted'
Expand-Archive -LiteralPath $archive -DestinationPath $extracted
$payload = Join-Path $extracted 'Morphflex-win-x64'
$manifestFile = Join-Path (Split-Path -Parent $archive) 'RELEASE_MANIFEST.json'
$manifest = Get-Content -LiteralPath $manifestFile -Raw | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $manifest.archiveSha256) {
    throw 'Archive hash mismatch.'
}
$checksum = Join-Path (Split-Path -Parent $archive) 'SHA256SUMS.txt'
if ((Get-Content -Raw -LiteralPath $checksum).Trim() -ne "$($manifest.archiveSha256)  $(Split-Path -Leaf $archive)") {
    throw 'Archive checksum record mismatch.'
}
$actualFiles = @(Get-ChildItem -LiteralPath $payload -File -Force -Recurse | ForEach-Object {
    [IO.Path]::GetRelativePath($payload, $_.FullName).Replace('\', '/')
})
if (@(Compare-Object @($manifest.files.path) $actualFiles -CaseSensitive).Count -ne 0) {
    throw 'Extracted file list does not match the release manifest.'
}
foreach ($expected in $manifest.files) {
    $file = Join-Path $payload $expected.path
    if ((Get-Item -LiteralPath $file).Length -ne $expected.size -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected.sha256) { throw "Hash or size mismatch for $file" }
}
"PASS archive and $($manifest.files.Count) payload hashes"

$tests = if ($TestExecutable) { (Resolve-Path -LiteralPath $TestExecutable).Path } else {
    Join-Path $root 'tests/Morphflex.Tests/bin/Release/net10.0-windows/Morphflex.Tests.exe'
}
$dashboard = Join-Path $payload 'Morphflex.exe'
$launcher = Join-Path $payload 'Morphflex.Launcher.exe'
$uiRuntime = Join-Path $fixture 'runtime-ui'
& $tests --seed-ui $uiRuntime
if ($LASTEXITCODE -ne 0) { throw 'UI seed failed.' }

$uipowershell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
$uiScript = Join-Path $PSScriptRoot 'Test-DashboardUi.ps1'
$uiArguments = @('-NoLogo', '-NoProfile', '-File', $uiScript, '-Executable', $dashboard, '-Runtime', $uiRuntime)
if ($DailyUse) { $uiArguments += '-DailyUse' }
& $uipowershell @uiArguments
$uiResult = $LASTEXITCODE
& $tests $fixture --system $launcher
$systemResult = $LASTEXITCODE
if ($uiResult -ne 0 -or $systemResult -ne 0) { throw "Release checks failed. UI exit $uiResult, system suite exit $systemResult." }
$bridge = Join-Path $payload 'Morphflex.TrayBridge.exe'
if (Test-Path -LiteralPath $bridge) {
    & $tests $fixture --tray-bridge $bridge
    if ($LASTEXITCODE -ne 0) { throw 'Extracted bridge regression failed.' }
}
