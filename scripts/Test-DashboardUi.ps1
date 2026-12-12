[CmdletBinding()]
param([Parameter(Mandatory)][string]$Executable,[Parameter(Mandatory)][string]$Runtime)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$messages = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'src/Morphflex.App/Strings/vi.json') | ConvertFrom-Json
$env:MORPHFLEX_ROOT = $Runtime
$marker = Join-Path $Runtime 'benchmark/dashboard-ready'
$env:MORPHFLEX_BENCHMARK_MARKER = 'dashboard-ready'
$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = $Executable
$start.UseShellExecute = $false
$proc = [Diagnostics.Process]::Start($start)

function Wait-Ui([scriptblock]$Check) {
    for ($i = 0; $i -lt 100; $i++) {
        $result = & $Check
        if ($result) { return $result }
        if ($proc.HasExited) { throw "Dashboard exited with code $($proc.ExitCode)." }
        Start-Sleep -Milliseconds 100
    }
    throw 'Timed out waiting for the expected UI element.'
}
function Find-Name($Base, [string]$Name) {
    $condition = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, $Name)
    return $Base.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}
function Click-Ui($Element) {
    $Element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Select-Ui($Element) {
    $Element.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Find-Selectable($Base, $Property, [string]$Value) {
    $condition = New-Object Windows.Automation.PropertyCondition($Property, $Value)
    foreach ($element in $Base.FindAll([Windows.Automation.TreeScope]::Descendants, $condition)) {
        $pattern = $null
        if ($element.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
            return $element
        }
    }
}
function Find-Id($Base, [string]$Id) {
    $condition = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    return $Base.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}

try {
    Wait-Ui { Test-Path -LiteralPath $marker } | Out-Null
    $window = Wait-Ui {
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) {
            [Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
        }
    }
    $new = Wait-Ui { Find-Name $window $messages.NewSeat }
    "PASS Vietnamese dashboard and first render"
    Click-Ui $new
    $cancel = Wait-Ui { Find-Name $window $messages.Cancel }
    Click-Ui $cancel
    "PASS seat editor opened and cancelled"
    $settings = Wait-Ui { Find-Selectable $window ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'Settings' }
    Select-Ui $settings
    Wait-Ui { Find-Name $window $messages.Backup } | Out-Null
    "PASS navigation into real settings"
    $language = Wait-Ui { Find-Id $window 'LanguageChoice' }
    $language.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $english = Wait-Ui { Find-Selectable $window ([Windows.Automation.AutomationElement]::NameProperty) 'English' }
    Select-Ui $english
    Click-Ui (Wait-Ui { Find-Name $window $messages.Save })
    Wait-Ui { Find-Name $window 'Export metadata' } | Out-Null
    "PASS switched to English at runtime"
} finally {
    if (-not $proc.HasExited) {
        $proc.CloseMainWindow() | Out-Null
        if (-not $proc.WaitForExit(2500)) { $proc.Kill(); $proc.WaitForExit() }
    }
    $proc.Dispose()
}
