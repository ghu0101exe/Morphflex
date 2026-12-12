[CmdletBinding()]
param([string]$BridgeExecutable)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $BridgeExecutable) {
    $BridgeExecutable = Join-Path $root '.tooling/tray-bridge-v1/Morphflex.TrayBridge.exe'
}
$bridge = Get-Item -LiteralPath $BridgeExecutable
if ($bridge.Name -ne 'Morphflex.TrayBridge.exe') { throw 'Point to the published Morphflex.TrayBridge.exe.' }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'MSBuild/Current/Bin/amd64/MSBuild.exe' |
    Select-Object -First 1
if (-not $msbuild) { throw 'Install the Visual Studio MSVC x64 toolchain and Windows SDK.' }

$testProject = Join-Path $root 'tests/Morphflex.TrayClient.Tests/Morphflex.TrayClient.Tests.vcxproj'
& $msbuild $testProject /nologo /m /v:minimal /p:Configuration=Release /p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw 'Native Tray client test build failed.' }

$testExe = Join-Path $root 'tests/Morphflex.TrayClient.Tests/bin/Release/x64/Morphflex.TrayClient.Tests.exe'
$fixture = Join-Path $root ('.tooling/native-tray-client-tests/' + [guid]::NewGuid().ToString('N'))
foreach ($suite in @('real', 'fixture', 'missing')) {
    $stage = Join-Path $fixture $suite
    $runtime = Join-Path $stage 'runtime with spaces'
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    $run = Join-Path $stage 'Morphflex.TrayClient.Tests.exe'
    if ($suite -eq 'real') {
        Get-ChildItem -LiteralPath $bridge.DirectoryName -File | Copy-Item -Destination $stage
    }
    if ($suite -eq 'fixture') {
        New-Item -ItemType Directory -Path $runtime | Out-Null
        Copy-Item -LiteralPath $testExe -Destination (Join-Path $stage 'Morphflex.TrayBridge.exe')
    }
    Copy-Item -LiteralPath $testExe -Destination $run
    & $run $suite $runtime
    if ($LASTEXITCODE -ne 0) { throw "Native Tray client suite failed ($suite, exit $LASTEXITCODE)." }
}
