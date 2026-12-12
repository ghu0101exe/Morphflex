[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$archive = (Resolve-Path -LiteralPath $Archive).Path
$fixture = Join-Path $root ('.tooling/release-smoke/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
$extracted = Join-Path $fixture 'extracted'
Expand-Archive -LiteralPath $archive -DestinationPath $extracted
$payload = Join-Path $extracted 'Morphflex-win-x64'
$manifestFile = Join-Path (Split-Path -Parent $archive) 'RELEASE_MANIFEST.json'
$manifest = Get-Content -LiteralPath $manifestFile -Raw | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $manifest.archiveSha256) {
    throw 'Archive hash mismatch.'
}
foreach ($expected in $manifest.files) {
    $file = Join-Path $payload $expected.path
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected.sha256) { throw "Hash mismatch for $file" }
}
"PASS archive and $($manifest.files.Count) payload hashes"

$tests = Join-Path $root 'tests/Morphflex.Tests/bin/Release/net10.0-windows/Morphflex.Tests.exe'
$dashboard = Join-Path $payload 'Morphflex.exe'
$launcher = Join-Path $payload 'Morphflex.Launcher.exe'
$uiRuntime = Join-Path $fixture 'runtime-ui'
& $tests --seed-ui $uiRuntime
if ($LASTEXITCODE -ne 0) { throw 'UI seed failed.' }

$uipowershell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
& $uipowershell -NoProfile -File (Join-Path $PSScriptRoot 'Test-DashboardUi.ps1') -Executable $dashboard -Runtime $uiRuntime
$uiResult = $LASTEXITCODE
& $tests $fixture --system $launcher
$systemResult = $LASTEXITCODE
if ($uiResult -ne 0 -or $systemResult -ne 0) { throw "Release checks failed. UI exit $uiResult, system suite exit $systemResult." }
