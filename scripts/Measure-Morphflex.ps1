[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Executable,
    [ValidateRange(1,15)][int]$Runs = 6,
    [ValidateRange(1,20)][int]$IdleSeconds = 5,
    [ValidateRange(1,25)][int]$SettleSeconds = 5,
    [switch]$Probe,
    [switch]$DisableTiering
)

$ErrorActionPreference = 'Stop'
$scriptRoot = Split-Path -Parent $PSScriptRoot
$exe = (Resolve-Path -LiteralPath $Executable).Path
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$target = Join-Path $morphflexTestRoot ('benchmark/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $target -Force | Out-Null
$runtime = Join-Path $target 'runtime'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MorphflexCounters
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Io { public ulong readCount, writeCount, otherCount, readBytes, writeBytes, otherBytes; }
    [DllImport("kernel32")] public static extern bool GetProcessIoCounters(IntPtr process, out Io counters);
    [DllImport("psapi")] static extern bool QueryWorkingSet(IntPtr process, IntPtr list, uint size);
    public static long PrivateWorkingSet(IntPtr handle, long total)
    {
        int pages = (int)Math.Min(1000000, total / 4096 * 2 + 2048);
        int bytes = (pages + 1) * IntPtr.Size;
        var memory = Marshal.AllocHGlobal(bytes);
        try
        {
            if (!QueryWorkingSet(handle, memory, (uint)bytes)) return -1;
            long count = Marshal.ReadIntPtr(memory).ToInt64();
            long privatePages = 0;
            for (int i = 0; i < count && i < pages; i++)
                if ((Marshal.ReadIntPtr(memory, (i + 1) * IntPtr.Size).ToInt64() & 256) == 0) privatePages++;
            return privatePages * Environment.SystemPageSize;
        }
        finally { Marshal.FreeHGlobal(memory); }
    }
}
'@

$previous = $env:MORPHFLEX_BENCHMARK_MARKER
$previousRoot = $env:MORPHFLEX_ROOT
try {
    $env:MORPHFLEX_ROOT = $runtime
    $results = @(for ($run = 1; $run -le $Runs; $run++) {
        $env:MORPHFLEX_BENCHMARK_MARKER = "ready-$run"
        $ready = if ($Probe) { Join-Path $target "ready-$run" } else { Join-Path $runtime "benchmark/ready-$run" }
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $sp = New-Object Diagnostics.ProcessStartInfo
        $sp.FileName = $exe
        $sp.WorkingDirectory = Split-Path -Parent $exe
        $sp.UseShellExecute = $false
        if ($DisableTiering) { $sp.Environment['DOTNET_TieredCompilation'] = '0' }
        if ($Probe) { $sp.Arguments = '"' + $ready + '"' }
        $proc = [Diagnostics.Process]::Start($sp)
        try {
            while (-not (Test-Path -LiteralPath $ready)) {
                if ($proc.HasExited) { throw "Benchmark target exited with code $($proc.ExitCode)." }
                if ($clock.ElapsedMilliseconds -ge 15000) { throw 'Dashboard readiness timed out.' }
                Start-Sleep -Milliseconds 15
            }
            $startup = $clock.ElapsedMilliseconds
            $phases = $null
            $signal = Get-Content -Raw -LiteralPath $ready -ErrorAction SilentlyContinue
            if ($signal -and $signal.StartsWith('{')) { $phases = $signal | ConvertFrom-Json }
            Start-Sleep -Seconds $SettleSeconds
            $proc.Refresh()
            $cpu = $proc.TotalProcessorTime.TotalMilliseconds
            $a = New-Object MorphflexCounters+Io
            $ioAvailable = [MorphflexCounters]::GetProcessIoCounters($proc.Handle, [ref]$a)
            $idle = [Diagnostics.Stopwatch]::StartNew()
            Start-Sleep -Seconds $IdleSeconds
            $proc.Refresh()
            $cpuPercent = 100 * ($proc.TotalProcessorTime.TotalMilliseconds - $cpu) / $idle.Elapsed.TotalMilliseconds
            $b = New-Object MorphflexCounters+Io
            $ioAvailable = $ioAvailable -and [MorphflexCounters]::GetProcessIoCounters($proc.Handle,[ref]$b)
            $private = [MorphflexCounters]::PrivateWorkingSet($proc.Handle, $proc.WorkingSet64)
            $gpu = $null
            try {
                $gpuSamples = (Get-Counter '\GPU Process Memory(*)\Dedicated Usage' -ErrorAction Stop).CounterSamples
                $ownSamples = @($gpuSamples | Where-Object { $_.InstanceName -like ('pid_' + $proc.Id + '_*') })
                if ($ownSamples.Count -gt 0) {
                    $gpu = ($ownSamples | Measure-Object -Property CookedValue -Sum).Sum
                }
            } catch {}
            [pscustomobject]@{
                run = $run
                startupMs = $startup
                appDataLoadedMs = $phases.loadedMs
                appInteractiveMs = $phases.interactiveMs
                disableTiering = [bool]$DisableTiering
                workingSetBytes = $proc.WorkingSet64
                privateWorkingSetBytes = if ($private -ge 0) { $private } else { $null }
                privateBytes = $proc.PrivateMemorySize64
                cpuPercentOfOneLogicalCore = [Math]::Round($cpuPercent, 3)
                readBytes = if ($ioAvailable) { $b.readBytes - $a.readBytes } else { $null }
                writeBytes = if ($ioAvailable) { $b.writeBytes - $a.writeBytes } else { $null }
                dedicatedGpuBytes = $gpu
                managerProcesses = 1
                fixtureSessions = 0
            }
        } finally {
            if (-not $proc.HasExited) {
                $proc.CloseMainWindow() | Out-Null
                if (-not $proc.WaitForExit(2000)) { $proc.Kill(); $proc.WaitForExit() }
            }
            $proc.Dispose()
        }
    })
    $path = Join-Path $target 'results.json'
    $results | ConvertTo-Json | Set-Content -LiteralPath $path -Encoding utf8
    $results | ConvertTo-Json
    "Saved benchmark: $path"
} finally {
    $env:MORPHFLEX_BENCHMARK_MARKER = $previous
    $env:MORPHFLEX_ROOT = $previousRoot
}
