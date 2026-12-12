[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][string]$TestExecutable,
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('en','vi')][string]$Language = 'en',
    [switch]$Baseline,
    [switch]$Empty,
    [switch]$StartupError,
    [switch]$CodexProjectMenu
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class MorphflexVisualCapture
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    private delegate bool VisitWindow(IntPtr hwnd, IntPtr data);
    [DllImport("user32")] private static extern bool EnumWindows(VisitWindow visit, IntPtr data);
    [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    public static IntPtr[] VisibleOwned(int pid, IntPtr except)
    {
        var result = new List<IntPtr>();
        EnumWindows((hwnd, _) => {
            int owner;
            Rect rect;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner == pid && hwnd != except && IsWindowVisible(hwnd) &&
                GetWindowRect(hwnd, out rect) && rect.Right - rect.Left > 65 && rect.Bottom - rect.Top > 25)
                result.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return result.ToArray();
    }

    public static void Save(int expectedPid, IntPtr hwnd, string file)
    {
        IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try { SavePhysicalWindow(expectedPid, hwnd, file); }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
    }

    public static void Resize(int expectedPid, IntPtr hwnd, int widthDip, int heightDip)
    {
        int owner;
        if (GetWindowThreadProcessId(hwnd, out owner) == 0 || owner != expectedPid)
            throw new InvalidOperationException("Window ownership is unavailable.");
        IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            uint dpi = GetDpiForWindow(hwnd);
            if (!SetWindowPos(hwnd, IntPtr.Zero, 0, 0, (int)(widthDip * dpi / 96), (int)(heightDip * dpi / 96), 6))
                throw new InvalidOperationException("Fixture resize failed.");
        }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
    }

    private static void SavePhysicalWindow(int expectedPid, IntPtr hwnd, string file)
    {
        int pid;
        Rect rect;
        if (GetWindowThreadProcessId(hwnd, out pid) == 0 || pid != expectedPid ||
            !GetWindowRect(hwnd, out rect)) throw new InvalidOperationException("Window ownership is unavailable.");
        using (var bitmap = new Bitmap(rect.Right - rect.Left, rect.Bottom - rect.Top))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var dc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(hwnd, dc, 2)) throw new InvalidOperationException("PrintWindow failed.");
            }
            finally { graphics.ReleaseHdc(dc); }
            bitmap.Save(file, ImageFormat.Png);
        }
    }
}
'@

$repo = Split-Path -Parent $PSScriptRoot
$messages = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $repo "src/Morphflex.App/Strings/$Language.json") | ConvertFrom-Json
$null = New-Item -ItemType Directory -Path $Output -Force
$destination = (Resolve-Path -LiteralPath $Output).Path
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$fixture = Join-Path $morphflexTestRoot ('visual-fixtures/' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $fixture -Force
$runtime = Join-Path $fixture 'runtime'
$population = if ($Empty) { 'empty' } else { 'populated' }
if (!$StartupError) {
    & $TestExecutable --seed-visual $runtime $Language $population
    if ($LASTEXITCODE -ne 0) { throw 'Fixture setup failed.' }
}

$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = (Resolve-Path -LiteralPath $Executable).Path
$start.WorkingDirectory = Split-Path -Parent $start.FileName
$start.UseShellExecute = $false
$start.EnvironmentVariables['MORPHFLEX_ROOT'] = $runtime
$start.EnvironmentVariables['MORPHFLEX_BENCHMARK_MARKER'] = 'visual-ready'
if ($StartupError) { $start.Arguments = '--root relative-fixture' }
$proc = [Diagnostics.Process]::Start($start)

function Wait-Ui([scriptblock]$Check) {
    for ($i = 0; $i -lt 75; $i++) {
        $result = & $Check
        if ($result) { return $result }
        if ($proc.HasExited) { throw "Dashboard exited with code $($proc.ExitCode)." }
        Start-Sleep -Milliseconds 100
    }
    throw "Timed out waiting for UI state: $Check"
}

function Find-Element($root, $property, [string]$value) {
    $condition = New-Object Windows.Automation.PropertyCondition($property, $value)
    $root.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}
function By-Name($root, [string]$name) {
    Find-Element $root ([Windows.Automation.AutomationElement]::NameProperty) $name
}
function By-Id($root, [string]$id) {
    Find-Element $root ([Windows.Automation.AutomationElement]::AutomationIdProperty) $id
}
function Invoke-Ui($element) {
    $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Select-Ui($element) {
    $element.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Select-Page([string]$key) {
    Select-Ui (Wait-Ui { By-Id $window $key })
    Start-Sleep -Milliseconds 220
}
function Save-Shot([string]$name, [IntPtr]$handle = $mainHandle) {
    Start-Sleep -Milliseconds 180
    [MorphflexVisualCapture]::Save($proc.Id, $handle, (Join-Path $destination "$name.png"))
    "$name ($([MorphflexVisualCapture]::GetDpiForWindow($handle)) DPI)"
}
function Owned-Window {
    [MorphflexVisualCapture]::VisibleOwned($proc.Id, $mainHandle) | Select-Object -First 1
}
function Scroll-Settings([double]$position) {
    $elements = $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $elements) {
        $scroll = $null
        if ($element.TryGetCurrentPattern([Windows.Automation.ScrollPattern]::Pattern, [ref]$scroll) -and $scroll.Current.VerticallyScrollable) {
            $scroll.SetScrollPercent([Windows.Automation.ScrollPattern]::NoScroll, $position)
            return $true
        }
    }
    return $false
}

try {
    if (!$StartupError) { Wait-Ui { Test-Path -LiteralPath (Join-Path $runtime 'benchmark/visual-ready') } | Out-Null }
    $mainHandle = Wait-Ui {
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { $proc.MainWindowHandle }
    }
    $window = [Windows.Automation.AutomationElement]::FromHandle($mainHandle)
    if ($StartupError) {
        Wait-Ui { By-Name $window $messages.ChangeRuntime } | Out-Null
        Save-Shot '12-startup-error'
        return
    }
    if ($CodexProjectMenu) {
        $search = Wait-Ui { By-Id $window 'Search' }
        $search.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Codex-Studio')
        Invoke-Ui (Wait-Ui { By-Name $window $messages.SeatActionsLabel })
        $context = Wait-Ui { Owned-Window }
        $menu = [Windows.Automation.AutomationElement]::FromHandle($context)
        Wait-Ui { By-Name $menu $messages.OpenCodexProject } | Out-Null
        Wait-Ui { By-Name $menu $messages.ResumeCodexProject } | Out-Null
        Save-Shot 'codex-project-menu' $context
        return
    }
    Save-Shot '01-accounts'
    if ($Empty -and -not $Baseline) {
        Select-Page 'Sessions'
        Save-Shot '02-sessions-empty'
        return
    }
    if ($Empty) { return }

    Select-Page 'Sessions'
    if (-not $Baseline) {
        Invoke-Ui (Wait-Ui { By-Name $window $messages.Resources })
        Wait-Ui { By-Name $window $messages.ResourcesUpdated } | Out-Null
    }
    Save-Shot '02-sessions'
    Select-Page 'Security'
    Save-Shot '04-security'
    Select-Page 'Settings'
    Save-Shot '05-settings'
    $languagePicker = Wait-Ui { By-Id $window 'LanguageChoice' }
    $expand = $languagePicker.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $popup = Wait-Ui { Owned-Window }
    Save-Shot '06-language-dropdown' $popup
    $expand.Collapse()
    if (!$Baseline -and (Scroll-Settings 100)) { Save-Shot '05-settings-integration' }

    Select-Page 'Accounts'
    Invoke-Ui (Wait-Ui { By-Name $window $messages.NewAccount })
    $dialogHandle = Wait-Ui { Owned-Window }
    Save-Shot '07-new-account' $dialogHandle
    $dialog = [Windows.Automation.AutomationElement]::FromHandle($dialogHandle)
    Invoke-Ui (Wait-Ui { By-Name $dialog $messages.Cancel })
    Wait-Ui { -not (Owned-Window) } | Out-Null

    if (-not $Baseline) {
        Invoke-Ui (Wait-Ui { By-Name $window $messages.SeatActionsLabel })
        $context = Wait-Ui { Owned-Window }
        Save-Shot '08-seat-context-menu' $context
        Select-Page 'Sessions'
        Invoke-Ui (Wait-Ui { By-Name $window $messages.Hibernate })
        $confirmHandle = Wait-Ui { Owned-Window }
        Save-Shot '09-hibernate-review' $confirmHandle
        $confirm = [Windows.Automation.AutomationElement]::FromHandle($confirmHandle)
        Invoke-Ui (Wait-Ui { By-Name $confirm $messages.Cancel })
        Wait-Ui { -not (Owned-Window) } | Out-Null
    }

    Select-Page 'Accounts'
    [MorphflexVisualCapture]::ShowWindow($mainHandle, 3) | Out-Null
    Save-Shot '10-accounts-maximized'
    if (-not $Baseline) {
        Invoke-Ui (Wait-Ui { By-Name $window $messages.Compact })
        Save-Shot '11-accounts-list'
        Invoke-Ui (Wait-Ui { By-Name $window $messages.GridView })
        [MorphflexVisualCapture]::ShowWindow($mainHandle, 9) | Out-Null
        [MorphflexVisualCapture]::Resize($proc.Id, $mainHandle, 1020, 680)
        Save-Shot '12-accounts-two-columns'
        [MorphflexVisualCapture]::Resize($proc.Id, $mainHandle, 810, 640)
        Save-Shot '13-accounts-one-column'
    }
} finally {
    $exit = Join-Path $runtime 'visual-exit'
    if (!$Empty -and !$StartupError) { [IO.File]::WriteAllText($exit, 'done') }
    if (!$proc.HasExited) {
        $proc.CloseMainWindow() | Out-Null
        if (!$proc.WaitForExit(2200)) { $proc.Kill(); $proc.WaitForExit() }
    }
    $proc.Dispose()
}
