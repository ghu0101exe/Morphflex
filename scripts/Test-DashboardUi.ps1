[CmdletBinding()]
param([Parameter(Mandatory)][string]$Executable,[Parameter(Mandatory)][string]$Runtime,[switch]$DailyUse)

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
    throw "Timed out waiting for the expected UI element at line $($MyInvocation.ScriptLineNumber)."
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
function Set-Field($Base, [string]$Id, [string]$Value) {
    $field = Wait-Ui { Find-Id $Base $Id }
    $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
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
    $language.SetFocus()
    $language.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $english = Wait-Ui {
        $property = [Windows.Automation.AutomationElement]::NameProperty
        $selected = Find-Selectable $window $property 'English'
        if ($selected) { return $selected }
        $sameProcess = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
        foreach ($surface in [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children, $sameProcess)) {
            $selected = Find-Selectable $surface $property 'English'
            if ($selected) { return $selected }
        }
    }
    Select-Ui $english
    Click-Ui (Wait-Ui { Find-Name $window $messages.Save })
    Wait-Ui { Find-Name $window 'Export metadata' } | Out-Null
    "PASS switched to English at runtime"
    foreach ($page in 'Accounts','Sessions','Security','Settings') {
        Wait-Ui { Find-Selectable $window ([Windows.Automation.AutomationElement]::AutomationIdProperty) $page } | Out-Null
    }
    if ((Find-Id $window 'AiAssets') -or (Find-Name $window 'AI Assets') -or (Find-Name $window 'API service')) {
        throw 'Retired workspaces are still exposed in the Dashboard.'
    }
    "PASS existing Accounts, Sessions, Security and Settings navigation, with retired workspaces removed"
    if ($DailyUse) {
        Select-Ui (Wait-Ui { Find-Selectable $window ([Windows.Automation.AutomationElement]::AutomationIdProperty) 'Accounts' })
        Click-Ui (Wait-Ui { Find-Name $window 'New account' })
        Set-Field $window 'AccountName' 'Daily fixture account'
        Set-Field $window 'Subscription' 'Fixture plan'
        Click-Ui (Wait-Ui { Find-Name $window 'Save' })
        Wait-Ui { Find-Name $window 'Local account saved. Link it when creating a seat.' } | Out-Null
        "PASS created a local account from the dashboard"

        Click-Ui (Wait-Ui { Find-Name $window 'New seat' })
        Set-Field $window 'Alias' 'DAILY1'
        Set-Field $window 'DisplayName' 'Daily fixture seat'
        $picker = Wait-Ui { Find-Id $window 'AccountLink' }
        $picker.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        Select-Ui (Wait-Ui { Find-Selectable $window ([Windows.Automation.AutomationElement]::NameProperty) 'Daily fixture account' })
        Click-Ui (Wait-Ui { Find-Name $window 'Save' })
        $row = Wait-Ui { Find-Name $window 'Select DAILY1' }
        $row.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
        "PASS created a browser seat linked to the local account"
        Click-Ui (Wait-Ui { Find-Name $window 'Manual quota' })
        Set-Field $window 'Product' 'Daily fixture product'
        Set-Field $window 'Window' 'Fixture window'
        Set-Field $window 'UsedPercent' '45'
        Click-Ui (Wait-Ui { Find-Name $window 'Save' })
        Click-Ui (Wait-Ui { Find-Name $window 'Quota details' })
        Wait-Ui {
            $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
                Where-Object { $_.Current.Name -like '*Daily fixture product*45%*55%*' } | Select-Object -First 1
        } | Out-Null
        "PASS manual quota displayed used and remaining percentages"
    }
} finally {
    if (-not $proc.HasExited) {
        $proc.CloseMainWindow() | Out-Null
        if (-not $proc.WaitForExit(2500)) { $proc.Kill(); $proc.WaitForExit() }
    }
    $proc.Dispose()
}
