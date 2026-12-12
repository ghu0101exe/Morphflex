[CmdletBinding()]
param([Parameter(Mandatory)][string]$BridgeExecutable)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $BridgeExecutable).ProviderPath
$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$fixture = Join-Path $morphflexTestRoot ('tray-contract-smoke/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $fixture | Out-Null
$fixtureRuntime = Join-Path $fixture 'runtime'
$utf8 = [Text.UTF8Encoding]::new($false, $true)

function Assert-Contract([bool]$Condition, [string]$Description) {
    if (-not $Condition) { throw "Contract failed. $Description" }
    "PASS $Description"
}

function Read-Exact($Stream, [int]$Size, $Token) {
    $buffer = [byte[]]::new($Size)
    $offset = 0
    while ($offset -lt $Size) {
        $read = $Stream.ReadAsync($buffer, $offset, $Size - $offset, $Token).WaitAsync($Token).GetAwaiter().GetResult()
        if ($read -eq 0) { throw 'A bridge frame ended early.' }
        $offset += $read
    }
    return ,$buffer
}

function Invoke-Exchange([string]$Json, [string]$Runtime = $fixtureRuntime) {
    $info = [Diagnostics.ProcessStartInfo]::new($exe)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.StandardInputEncoding = $utf8
    $info.ArgumentList.Add('--root')
    $info.ArgumentList.Add($Runtime)
    $process = [Diagnostics.Process]::Start($info)
    if (-not $process) { throw 'The bridge fixture failed to start.' }
    $watchdog = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(15))
    try {
        $request = $utf8.GetBytes($Json)
        if ($request.Length -eq 0 -or $request.Length -gt 16384) { throw 'Invalid fixture request length.' }
        $header = [BitConverter]::GetBytes([uint32]$request.Length)
        $writer = $process.StandardInput.BaseStream
        $writer.Write($header, 0, $header.Length)
        $writer.Write($request, 0, $request.Length)
        $process.StandardInput.Close()
        $output = $process.StandardOutput.BaseStream
        $size = [BitConverter]::ToUInt32((Read-Exact $output 4 $watchdog.Token), 0)
        if ($size -eq 0 -or $size -gt 2097152) { throw 'The bridge response length is out of bounds.' }
        $reply = $utf8.GetString((Read-Exact $output $size $watchdog.Token)) | ConvertFrom-Json -AsHashtable
        if (-not $process.WaitForExit(3000) -or $process.ExitCode -ne 0 -or $reply.version -ne 1) {
            throw 'The bridge did not complete the version-1 exchange.'
        }
        return $reply
    } finally {
        $watchdog.Dispose()
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}

$snapshot = Invoke-Exchange '{"version":1,"operation":"snapshot"}'
Assert-Contract ($snapshot.ok -and $snapshot.result.registeredSeats -eq 0 -and $snapshot.result.runningSeats -eq 0 -and
    $snapshot.result.standbySeats -eq 0 -and $null -eq $snapshot.result.lowQuotaSeats -and
    $snapshot.result.seats.Count -eq 0 -and $null -eq $snapshot.result.resources -and
    $snapshot.result.preferences.privacyMode -and $snapshot.result.preferences.closeBehavior -eq 'close' -and
    -not $snapshot.result.preferences.startAtSignIn -and $snapshot.result.preferences.mode -eq 'launcherOnly' -and
    $snapshot.result.otherSeats -eq 0) 'Snapshot, Launcher Only, unknown quota and default privacy'

$resources = Invoke-Exchange '{"version":1,"operation":"snapshot","includeResources":true}'
Assert-Contract ($resources.ok -and $resources.result.resources.bridgeWorkingSetBytes -gt 0 -and
    $resources.result.resources.managedWorkingSetBytes -eq 0 -and $resources.result.resources.activeJobs -eq 0 -and
    $resources.result.resources.complete) 'Separate bridge and empty managed fleet measurements'

$refresh = Invoke-Exchange '{"version":1,"operation":"refresh"}'
Assert-Contract ($refresh.ok -and $refresh.result.results.Count -eq 0) 'Explicit refresh with no eligible accounts'

$preview = Invoke-Exchange '{"version":1,"operation":"previewHibernate"}'
Assert-Contract ($preview.ok -and $preview.result.sessions.Count -eq 0) 'Empty reviewed-session preview'
$target = '{"seatId":"10000000-0000-4000-8000-000000000001","sessionId":"20000000-0000-4000-8000-000000000001"}'
$activation = Invoke-Exchange ('{"version":1,"operation":"activationTarget","target":' + $target + '}')
Assert-Contract ($activation.ok -and $activation.result.status -eq 'session-changed' -and
    $null -eq $activation.result.windowHandle) 'No activation handle for a stale session'
$hibernate = Invoke-Exchange ('{"version":1,"operation":"hibernate","reviewed":[' + $target + ']}')
Assert-Contract ($hibernate.ok -and $hibernate.result.results.Count -eq 1 -and
    $hibernate.result.results[0].status -eq 'already-stopped') 'Session-bound hibernation for a stopped fixture'

$preferences = Invoke-Exchange '{"version":1,"operation":"setPreferences","preferences":{"closeBehavior":"tray","mode":"lightweightTray"}}'
$reopened = Invoke-Exchange '{"version":1,"operation":"snapshot"}'
Assert-Contract ($preferences.ok -and $reopened.ok -and $reopened.result.preferences.privacyMode -and
    $reopened.result.preferences.closeBehavior -eq 'tray' -and $reopened.result.preferences.mode -eq 'lightweightTray' -and
    -not $reopened.result.preferences.startAtSignIn) 'Explicit mode and partial preferences survive a new process'

$unused = Join-Path $fixture 'unused-runtime'
$badFrame = Invoke-Exchange '{"version":1,"operation":"snapshot","operation":"refresh"}' $unused
$badRequest = Invoke-Exchange '{"version":1,"operation":"hibernate","reviewed":[]}' $unused
$badVersion = Invoke-Exchange '{"version":2,"operation":"snapshot"}' $unused
Assert-Contract (-not $badFrame.ok -and $badFrame.error -eq 'bad-frame' -and
    -not $badRequest.ok -and $badRequest.error -eq 'bad-request' -and
    -not $badVersion.ok -and $badVersion.error -eq 'unsupported-version' -and
    -not (Test-Path -LiteralPath $unused)) 'Malformed requests rejected before runtime creation'
