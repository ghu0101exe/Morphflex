[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][string]$ValidationPayload,
    [string]$Python = 'python.exe'
)

$ErrorActionPreference = 'Stop'
$oldRoot = (Resolve-Path -LiteralPath $Source).Path
$newRoot = [IO.Path]::GetFullPath($Destination)
$payload = (Resolve-Path -LiteralPath $ValidationPayload).Path
if ([IO.Path]::GetPathRoot($oldRoot) -ne [IO.Path]::GetPathRoot($newRoot) -or (Test-Path -LiteralPath $newRoot) -or
    $newRoot.StartsWith($oldRoot + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose a fresh destination on the same fixed volume outside the original runtime.'
}
$parent = (Resolve-Path -LiteralPath (Split-Path -Parent $newRoot)).Path
$null = [Reflection.Assembly]::LoadFrom((Join-Path $payload 'Morphflex.Core.dll'))
$null = [Reflection.Assembly]::LoadFrom((Join-Path $payload 'Morphflex.Platform.dll'))
[Morphflex.Platform.RuntimePaths]::Inspect($parent)
[Morphflex.Platform.RuntimePaths]::Inspect($newRoot)
$paths = [Morphflex.Platform.RuntimePaths]::new($oldRoot)
$store = [Morphflex.Platform.RegistryStore]::new($paths)
$sessions = [Morphflex.Platform.SessionService]::new($store,[Morphflex.Platform.Adapters]::new($paths))
$sessions.Recover([Threading.CancellationToken]::None)
if (@($store.Active()).Count) { throw 'Close the managed provider applications before relocating the runtime.' }
if (@(Get-Process -Name 'Morphflex','Morphflex.Tray','Morphflex.TrayBridge','Morphflex.Launcher' -ErrorAction SilentlyContinue).Count) {
    throw 'Exit MORPHFLEX managers before relocating any runtime.'
}
foreach ($alias in 'CB1','CB2') {
    $checkpoint = $paths.At("live-auth-$alias.json")
    if ((Test-Path -LiteralPath $checkpoint) -and (Get-Content -LiteralPath $checkpoint -Raw | ConvertFrom-Json).state -in 'starting','awaiting-user','verifying') {
        throw 'Finish the pending authorized sign-in before relocating the runtime.'
    }
}
$null = Get-Command $Python -CommandType Application
$original = $store.Catalog()
[IO.Directory]::Move($oldRoot,$newRoot)
try {
    $actual = [Morphflex.Platform.RuntimePaths]::new($newRoot)
    & $Python (Join-Path $PSScriptRoot 'Relocate-RuntimeMetadata.py') $oldRoot $newRoot
    if ($LASTEXITCODE) { throw 'Metadata relocation failed.' }
} catch {
    if (!(Test-Path -LiteralPath $oldRoot) -and (Test-Path -LiteralPath $newRoot)) { [IO.Directory]::Move($newRoot,$oldRoot) }
    throw
}
$verified = [Morphflex.Platform.RegistryStore]::new($actual).Catalog()
if (@(Compare-Object @($original.Seats.Id) @($verified.Seats.Id)).Count -or
    @(Compare-Object @($original.Accounts.Id) @($verified.Accounts.Id)).Count) { throw 'Relocated seat or account identifiers changed.' }
[pscustomobject]@{Runtime=$newRoot;Seats=$verified.Seats.Count;Accounts=$verified.Accounts.Count;ExistingHistory=$verified.Sessions.Count}
