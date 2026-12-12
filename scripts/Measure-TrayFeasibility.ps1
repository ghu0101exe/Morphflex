[CmdletBinding()]
param([string]$Dashboard, [ValidateRange(1, 10)][int]$IdleSeconds = 2)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$run = Join-Path $morphflexTestRoot ('tray-feasibility/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $locator -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'An existing Visual Studio x64 C toolchain is required for this probe.' }
$msvc = Get-ChildItem -LiteralPath (Join-Path $vs 'VC/Tools/MSVC') -Directory |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10'
$sdkVersion = Get-ChildItem -LiteralPath (Join-Path $sdk 'Lib') -Directory |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'um/x64/user32.lib') } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $sdkVersion) { throw 'The Windows SDK x64 libraries are unavailable.' }
$cl = Join-Path $msvc.FullName 'bin/Hostx64/x64/cl.exe'
$include = Join-Path $sdk "Include/$($sdkVersion.Name)"
$exe = Join-Path $run 'TrayProbe.exe'
$source = Join-Path $root 'tests/Morphflex.TrayProbe/TrayProbe.c'
& $cl /nologo /W4 /WX /O1 /MT /DUNICODE /D_UNICODE /D_WIN32_WINNT=0x0A00 "/I$($msvc.FullName)/include" "/I$include/um" "/I$include/shared" "/I$include/ucrt" "/Fo$run/TrayProbe.obj" "/Fe$exe" $source /link /SUBSYSTEM:WINDOWS "/LIBPATH:$($msvc.FullName)/lib/x64" "/LIBPATH:$($sdkVersion.FullName)/um/x64" "/LIBPATH:$($sdkVersion.FullName)/ucrt/x64" user32.lib shell32.lib gdi32.lib psapi.lib
if ($LASTEXITCODE -ne 0) { throw 'Native probe compilation failed.' }
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MorphflexTrayFixtureWindows
{
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
'@

function Wait-Marker($Process, $Path) {
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path -LiteralPath $Path)) {
        if ($Process.HasExited) { throw "Fixture exited with code $($Process.ExitCode)." }
        if ($deadline.Elapsed.TotalSeconds -gt 15) { throw 'Timed out waiting for the fixture.' }
        Start-Sleep -Milliseconds 10
    }
}
function Stop-Fixture($Process, [IntPtr]$Window) {
    if (-not $Process -or $Process.HasExited) { return }
    [uint32]$owner = 0
    if ($Window -ne [IntPtr]::Zero) {
        [MorphflexTrayFixtureWindows]::GetWindowThreadProcessId($Window, [ref]$owner) | Out-Null
        if ($owner -eq $Process.Id) {
            [MorphflexTrayFixtureWindows]::PostMessage($Window, 16, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
        }
    } else { $Process.CloseMainWindow() | Out-Null }
    if (-not $Process.WaitForExit(2000)) { $Process.Kill(); $Process.WaitForExit() }
}

$dash = $null
$dashboardSample = $null
try {
    if ($Dashboard) {
        $data = Join-Path $run 'dashboard-runtime'
        $start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Dashboard).Path)
        $start.UseShellExecute = $false
        $start.Environment['MORPHFLEX_ROOT'] = $data
        $start.Environment['MORPHFLEX_BENCHMARK_MARKER'] = 'tray-comparison'
        $dash = [Diagnostics.Process]::Start($start)
        Wait-Marker $dash (Join-Path $data 'benchmark/tray-comparison')
        Start-Sleep -Seconds 5
        $dash.Refresh()
        $dashboardSample = $dash.WorkingSet64
    }
    $results = @(foreach ($mode in @('resident','visible','cycle','recovery','resident-repeat')) {
        $marker = Join-Path $run "$mode.json"
        $start = [Diagnostics.ProcessStartInfo]::new($exe)
        $start.UseShellExecute = $false
        $start.ArgumentList.Add($(if ($mode -eq 'resident-repeat') { 'resident' } else { $mode }))
        $start.ArgumentList.Add((Join-Path $root 'assets/icons/Morphflex.ico'))
        $start.ArgumentList.Add($marker)
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $process = [Diagnostics.Process]::Start($start)
        $window = [IntPtr]::Zero
        try {
            Wait-Marker $process $marker
            $readyMs = $clock.ElapsedMilliseconds
            $detail = Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
            $window = [IntPtr]([long]$detail.host)
            $process.Refresh()
            $before = $process.TotalProcessorTime.TotalMilliseconds
            $idle = [Diagnostics.Stopwatch]::StartNew()
            Start-Sleep -Seconds $IdleSeconds
            $process.Refresh()
            if ($dash) { $dash.Refresh() }
            [pscustomobject]@{
                Scenario = $mode
                ReadyMilliseconds = $readyMs
                TrayWorkingSetBytes = $process.WorkingSet64
                TrayPrivateBytes = $process.PrivateMemorySize64
                CpuPercentOneLogicalCore = [Math]::Round(100 * ($process.TotalProcessorTime.TotalMilliseconds - $before) / $idle.Elapsed.TotalMilliseconds, 3)
                DashboardWorkingSetBytes = if ($dash) { $dash.WorkingSet64 } else { $null }
                CombinedWorkingSetBytes = if ($dash) { $dash.WorkingSet64 + $process.WorkingSet64 } else { $null }
                Details = $detail
            }
        } finally {
            Stop-Fixture $process $window
            $process.Dispose()
        }
    })
    $report = [ordered]@{
        Os = [Environment]::OSVersion.VersionString
        Compiler = $msvc.Name
        WindowsSdk = $sdkVersion.Name
        DashboardAloneWorkingSetBytes = $dashboardSample
        Results = $results
    }
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $run 'report.json') -Encoding utf8
    $report | ConvertTo-Json -Depth 5
    "Saved benchmark: $run"
} finally {
    Stop-Fixture $dash ([IntPtr]::Zero)
    if ($dash) { $dash.Dispose() }
}
