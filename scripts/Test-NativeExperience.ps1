[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Payload,
    [Parameter(Mandatory)][string]$TestExecutable,
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('en','vi')][string]$Language = 'en',
    [switch]$VisualOnly,
    [switch]$TaskbarOnly,
    [switch]$ModesOnly,
    [switch]$DashboardIdentityOnly
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Accessibility, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -ReferencedAssemblies Accessibility, System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Accessibility;

public static class FleetWindows {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct IconIdentifier { public int Size; public IntPtr Window; public uint Id; public Guid Guid; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Mouse { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public Mouse Mouse; }
    private delegate bool Visit(IntPtr hwnd, IntPtr data);
    [DllImport("user32")] private static extern bool EnumWindows(Visit visit, IntPtr data);
    [DllImport("user32")] private static extern bool EnumChildWindows(IntPtr hwnd, Visit visit, IntPtr data);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder buffer, int size);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder buffer, int size);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string klass, string title);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr hwnd, string key);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32")] private static extern IntPtr GetDlgItem(IntPtr hwnd, int control);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wp, string lp, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32")] private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wp, IntPtr lp, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string text);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern uint GetDoubleClickTime();
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);
    [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("shell32")] private static extern int Shell_NotifyIconGetRect(ref IconIdentifier icon, out Rect rect);
    [DllImport("oleacc")] private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible result);
    [DllImport("oleacc")] private static extern int AccessibleChildren(IAccessible parent, int start, int count,
        [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex=2, ArraySubType=UnmanagedType.Struct)] object[] children, out int obtained);
    [DllImport("psapi")] private static extern bool QueryWorkingSet(IntPtr process, IntPtr list, uint size);

    public static long PrivateWorkingSet(IntPtr process, long total) {
        int pages = (int)Math.Min(1000000, total / Environment.SystemPageSize * 2 + 2048);
        int bytes = (pages + 1) * IntPtr.Size;
        var memory = Marshal.AllocHGlobal(bytes);
        try {
            if (!QueryWorkingSet(process, memory, (uint)bytes)) return -1;
            long count = Marshal.ReadIntPtr(memory).ToInt64();
            long privatePages = 0;
            for (int i = 0; i < count && i < pages; i++)
                if ((Marshal.ReadIntPtr(memory, (i + 1) * IntPtr.Size).ToInt64() & 256) == 0) privatePages++;
            return privatePages * Environment.SystemPageSize;
        } finally { Marshal.FreeHGlobal(memory); }
    }

    public static IntPtr Window(int pid, string klass, bool visible) {
        IntPtr result = IntPtr.Zero;
        EnumWindows((hwnd, data) => {
            int owner;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner != pid || (visible && !IsWindowVisible(hwnd))) return true;
            var name = new System.Text.StringBuilder(256);
            GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() != klass) return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public static IntPtr Dashboard(string scope) {
        IntPtr result = IntPtr.Zero;
        EnumWindows((hwnd, data) => {
            if (GetProp(hwnd, "Morphflex.Dashboard." + scope) == IntPtr.Zero || !IsWindowVisible(hwnd)) return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public static IntPtr Named(int pid, string title) {
        IntPtr result = IntPtr.Zero;
        EnumWindows((hwnd, data) => {
            int owner;
            GetWindowThreadProcessId(hwnd, out owner);
            var text = new System.Text.StringBuilder(256);
            if (owner != pid || !IsWindowVisible(hwnd) || GetWindowText(hwnd,text,text.Capacity) == 0 ||
                text.ToString() != title) return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public static bool Ready(IntPtr host) {
        IntPtr result;
        return SendMessageTimeout(host, 0x800B, IntPtr.Zero, IntPtr.Zero, 2, 400, out result) != IntPtr.Zero && result.ToInt64() == 1;
    }

    public static bool ClickButton(int expected, IntPtr hwnd) {
        int owner;
        var klass = new System.Text.StringBuilder(30);
        if (GetWindowThreadProcessId(hwnd, out owner) == 0 || owner != expected ||
            GetClassName(hwnd, klass, klass.Capacity) == 0 || klass.ToString() != "Button") return false;
        return PostMessage(hwnd, 0x00F5, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool SelectFixtureSeat(int expected, IntPtr flyout, string alias) {
        int owner;
        const int rows = 100;
        if (GetWindowThreadProcessId(flyout, out owner) == 0 || owner != expected) return false;
        var list = GetDlgItem(flyout, rows);
        var type = new System.Text.StringBuilder(30);
        if (GetClassName(list, type, type.Capacity) == 0 || !String.Equals(type.ToString(), "ListBox", StringComparison.OrdinalIgnoreCase)) return false;
        IntPtr result;
        return SendMessageTimeout(list, 0x018C, new IntPtr(-1), alias, 2, 500, out result) != IntPtr.Zero &&
            result.ToInt64() >= 0 && PostMessage(flyout, 0x0111, new IntPtr(rows | 0x10000), list);
    }

    public static bool IconRect(IntPtr host, out Rect rect) {
        var icon = new IconIdentifier { Size = Marshal.SizeOf(typeof(IconIdentifier)), Window = host, Id = 1 };
        return Shell_NotifyIconGetRect(ref icon, out rect) >= 0 && rect.Right > rect.Left && rect.Bottom > rect.Top;
    }

    public static IntPtr TaskList(IntPtr shell) {
        IntPtr result = IntPtr.Zero;
        EnumChildWindows(shell, (hwnd, data) => {
            var name = new System.Text.StringBuilder(64);
            GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() != "MSTaskListWClass") return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public static Rect[] TaskButtonRects(IntPtr shell, string nameFilter) {
        var bounds = new List<Rect>();
        var taskList = TaskList(shell);
        var iid = typeof(IAccessible).GUID;
        IAccessible tasks;
        if (taskList == IntPtr.Zero || AccessibleObjectFromWindow(taskList, unchecked((uint)-4), ref iid, out tasks) < 0 || tasks == null)
            return bounds.ToArray();
        try {
            var children = new object[Math.Min(tasks.accChildCount, 200)];
            int obtained;
            if (children.Length == 0 || AccessibleChildren(tasks, 0, children.Length, children, out obtained) < 0) return bounds.ToArray();
            for (int i = 0; i < obtained; i++) {
                var element = children[i] as IAccessible ?? tasks;
                var child = children[i] is int ? children[i] : 0;
                try {
                    var name = element.get_accName(child);
                    if (name == null || name.IndexOf(nameFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    int x, y, width, height;
                    element.accLocation(out x, out y, out width, out height, child);
                    if (width < 12 || width > 250 || height < 12 || height > 65) continue;
                    var center = new Point { X = x + width / 2, Y = y + height / 2 };
                    IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
                    try {
                        if (GetAncestor(WindowFromPoint(center), 2) != shell) continue;
                    } finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
                    var rect = new Rect { Left = x, Top = y, Right = x + width, Bottom = y + height };
                    if (!bounds.Contains(rect)) bounds.Add(rect);
                } catch (COMException) { }
            }
            return bounds.ToArray();
        } finally { Marshal.ReleaseComObject(tasks); }
    }

    public static bool OpenIconOrOverflow(IntPtr host) {
        Rect bounds;
        if (!IconRect(host, out bounds) || bounds.Right - bounds.Left > 60 || bounds.Bottom - bounds.Top > 60) return false;
        return ClickOwnedWindow(FindWindow("Shell_TrayWnd", null), (bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
    }

    public static bool ClickOwnedWindow(IntPtr root, int x, int y) {
        if (root == IntPtr.Zero) return false;
        IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            var center = new Point { X = x, Y = y };
            if (GetAncestor(WindowFromPoint(center), 2) != root) return false;
            Point previous;
            if (!GetCursorPos(out previous) || !SetCursorPos(center.X, center.Y)) return false;
            var click = new[] { new Input { Mouse = new Mouse { Flags = 2 } }, new Input { Mouse = new Mouse { Flags = 4 } } };
            var sent = SendInput(2, click, Marshal.SizeOf(typeof(Input))) == 2;
            System.Threading.Thread.Sleep(85);
            SetCursorPos(previous.X, previous.Y);
            return sent;
        } finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
    }

    public static bool ClickOwnedControl(int expected, IntPtr root, int control) {
        int owner;
        if (GetWindowThreadProcessId(root, out owner) == 0 || owner != expected) return false;
        var button = GetDlgItem(root, control);
        IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            Rect bounds;
            if (button == IntPtr.Zero || !GetWindowRect(button, out bounds)) return false;
            return ClickOwnedWindow(root, (bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
        } finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
    }

    public static void Capture(int expected, IntPtr hwnd, string path) {
        int owner;
        Rect bounds;
        IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            if (GetWindowThreadProcessId(hwnd, out owner) == 0 || owner != expected || !IsWindowVisible(hwnd) ||
                !GetWindowRect(hwnd, out bounds)) throw new InvalidOperationException("The fixture HWND is unavailable.");
            using (var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top))
            using (var graphics = Graphics.FromImage(bitmap)) {
                IntPtr dc = graphics.GetHdc();
                try {
                    if (!PrintWindow(hwnd, dc, 2)) throw new InvalidOperationException("The fixture HWND could not be rendered.");
                } finally { graphics.ReleaseHdc(dc); }
                bitmap.Save(path, ImageFormat.Png);
            }
        } finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
    }

    public static void CaptureSmallRect(double left, double top, double width, double height, string path) {
        if (width < 10 || height < 10 || width > 250 || height > 80) throw new InvalidOperationException("Unexpected Shell control bounds.");
        IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            using (var bitmap = new Bitmap((int)width, (int)height))
            using (var graphics = Graphics.FromImage(bitmap)) {
                graphics.CopyFromScreen((int)left, (int)top, 0, 0, bitmap.Size);
                bitmap.Save(path, ImageFormat.Png);
            }
        } finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
    }
}
'@

$repo = Split-Path -Parent $PSScriptRoot
$payload = (Resolve-Path -LiteralPath $Payload).Path
$null = New-Item -ItemType Directory -Path $Output -Force
$output = (Resolve-Path -LiteralPath $Output).Path
. (Join-Path $PSScriptRoot 'LocalPaths.ps1')
$fixture = Join-Path $morphflexTestRoot ('native-experience-fixtures/' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $fixture -Force
$runtime = Join-Path $fixture 'runtime'
$messages = Get-Content -LiteralPath (Join-Path $repo "src/Morphflex.App/Strings/$Language.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$viTray = '{"Standby":"Hi\u1ec7n t\u1ea5t c\u1ea3","Hibernate":"\u0110\u00f3ng t\u1ea5t c\u1ea3 phi\u00ean","Approve":"Y\u00eau c\u1ea7u \u0111\u00f3ng an to\u00e0n","Back":"Quay l\u1ea1i"}' | ConvertFrom-Json
$measurements = New-Object 'System.Collections.Generic.List[object]'

function Wait-State([scriptblock]$Check, [string]$Description, [int]$Timeout = 9000) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $Timeout) {
        $result = & $Check
        if ($result) { return $result }
        Start-Sleep -Milliseconds 25
    }
    throw "Timed out: $Description"
}
function Start-Scoped([string]$Name, [string]$Root, [string]$Arguments = '') {
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = Join-Path $payload "$Name.exe"
    $start.WorkingDirectory = $payload
    $start.Arguments = "$Arguments --root " + '"' + $Root + '"'
    $start.UseShellExecute = $false
    $start.EnvironmentVariables.Remove('MORPHFLEX_BENCHMARK_MARKER')
    [Diagnostics.Process]::Start($start)
}
function Scope([string]$Root) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Root.ToUpperInvariant())))).Replace('-', '').Substring(0,24) }
    finally { $sha.Dispose() }
}
function Callback([IntPtr]$Window, [int]$Code) {
    if (![FleetWindows]::PostMessage($Window, 0x800A, [IntPtr]::Zero, [IntPtr](0x10000 -bor $Code))) {
        throw 'Could not post the fixture notification-area event.'
    }
}
function Screenshot([int]$Owner, [IntPtr]$Window, [string]$Name) {
    Start-Sleep -Milliseconds 170
    [FleetWindows]::Capture($Owner, $Window, (Join-Path $output "$Name.png"))
    "CAPTURE $Name at $([FleetWindows]::GetDpiForWindow($Window)) DPI"
}
function Owner([IntPtr]$Window) {
    [int]$id = 0
    $null = [FleetWindows]::GetWindowThreadProcessId($Window, [ref]$id)
    $id
}
function UiName([IntPtr]$Window, [string]$Name) {
    $root = [Windows.Automation.AutomationElement]::FromHandle($Window)
    $condition = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,$Name)
    $root.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
}
function UiId([IntPtr]$Window, [string]$Id) {
    $root = [Windows.Automation.AutomationElement]::FromHandle($Window)
    $condition = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty,$Id)
    $root.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
}
function Set-FixtureField([IntPtr]$Window, [string]$Id, [string]$Value) {
    $field = Wait-State { UiId $Window $Id } "appearance field $Id"
    $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
}
function UiClick($Element) {
    $pattern = $null
    if ($Element.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)) {
        $pattern.Invoke()
    } elseif (![FleetWindows]::ClickButton($Element.Current.ProcessId,[IntPtr]$Element.Current.NativeWindowHandle)) {
        throw 'The requested fixture control could not be invoked.'
    }
}
function Select-UiChoice([IntPtr]$Window, [string]$Pattern, [switch]$ById) {
    $entry = Wait-State {
        $root = [Windows.Automation.AutomationElement]::FromHandle($Window)
        foreach ($item in $root.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)) {
            $value = if ($ById) { $item.Current.AutomationId } else { $item.Current.Name }
            $select = $null
            if ($value -like $Pattern -and $item.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern,[ref]$select)) {
                $select
                break
            }
        }
    } "select $Pattern"
    $entry.Select()
}
function Select-FixtureCombo([IntPtr]$Window, [string]$Id, [string]$Value) {
    $box = Wait-State { UiId $Window $Id } "combo $Id"
    $box.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Select-UiChoice $Window $Value
}
function Sample([string]$Scenario, $Process) {
    Start-Sleep -Milliseconds 800
    $Process.Refresh()
    $cpu = $Process.TotalProcessorTime.TotalMilliseconds
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Milliseconds 1800
    $Process.Refresh()
    $privateWork = [FleetWindows]::PrivateWorkingSet($Process.Handle,$Process.WorkingSet64)
    $entry = [pscustomobject]@{
        scenario = $Scenario
        workingSetBytes = $Process.WorkingSet64
        privateWorkingSetBytes = if ($privateWork -ge 0) { $privateWork } else { $null }
        privateBytes = $Process.PrivateMemorySize64
        processCount = 1
        cpuPercentOfCore = [Math]::Round(($Process.TotalProcessorTime.TotalMilliseconds - $cpu) * 100 / $clock.Elapsed.TotalMilliseconds,3)
    }
    $measurements.Add($entry)
    $entry | ConvertTo-Json -Compress
}
function Observe-ProcessPeak($Process,[hashtable]$Peak) {
    try {
        if ($Process.HasExited) { return }
        $Process.Refresh()
        if ($Process.WorkingSet64 -le $Peak.workingSetBytes) { return }
        $Peak.workingSetBytes = $Process.WorkingSet64
        $Peak.privateBytes = $Process.PrivateMemorySize64
        $private = [FleetWindows]::PrivateWorkingSet($Process.Handle,$Process.WorkingSet64)
        $Peak.privateWorkingSetBytes = if ($private -ge 0) { $private } else { $null }
    } catch [InvalidOperationException] {} catch [ComponentModel.Win32Exception] {}
}
function Read-Exact($Stream,[int]$Length,[scriptblock]$Observe) {
    $bytes = New-Object byte[] $Length
    $offset = 0
    while ($offset -lt $Length) {
        $task = $Stream.ReadAsync($bytes,$offset,$Length - $offset)
        if ($Observe) {
            $limit = [Diagnostics.Stopwatch]::StartNew()
            while (!$task.Wait(20) -and $limit.ElapsedMilliseconds -lt 7500) { & $Observe }
        } else { $null = $task.Wait(7500) }
        if (!$task.IsCompleted -or $task.Result -le 0) { throw 'Incomplete fixture bridge frame.' }
        $offset += $task.Result
    }
    return ,$bytes
}
function Bridge([string]$Root,[hashtable]$Request,[switch]$AllowFailure) {
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = Join-Path $payload 'Morphflex.TrayBridge.exe'
    $start.Arguments = '--root "' + $Root + '"'
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $proc = [Diagnostics.Process]::Start($start)
    try {
        $peak = @{ workingSetBytes=0; privateBytes=$null; privateWorkingSetBytes=$null }
        $observe = if ($Request.operation -eq 'snapshot' -and $Request.includeResources -and !$VisualOnly) {
            { Observe-ProcessPeak $proc $peak }
        }
        $Request.version = 1
        $bytes = [Text.Encoding]::UTF8.GetBytes(($Request | ConvertTo-Json -Depth 8 -Compress))
        $prefix = [BitConverter]::GetBytes([int]$bytes.Length)
        $write = $proc.StandardInput.BaseStream
        $write.Write($prefix,0,$prefix.Length)
        $write.Write($bytes,0,$bytes.Length)
        $proc.StandardInput.Close()
        $read = $proc.StandardOutput.BaseStream
        $size = [BitConverter]::ToInt32((Read-Exact $read 4 $observe),0)
        if ($size -lt 1 -or $size -gt 2097152) { throw 'Fixture bridge returned an invalid length.' }
        $reply = [Text.Encoding]::UTF8.GetString((Read-Exact $read $size $observe)) | ConvertFrom-Json
        if (!$proc.WaitForExit(2500) -or $reply.version -ne 1 -or (!$reply.ok -and !$AllowFailure)) { throw "Bridge fixture failed: $($reply.error)" }
        if ($Request.operation -eq 'snapshot' -and $reply.result.resources -and !$VisualOnly) {
            $measurements.Add([pscustomobject]@{
                scenario='transient-bridge'; workingSetBytes=$reply.result.resources.bridgeWorkingSetBytes; lifetimeMs=$sw.ElapsedMilliseconds
                sampledPeakWorkingSetBytes=$peak.workingSetBytes; privateWorkingSetBytes=$peak.privateWorkingSetBytes
                privateBytes=$peak.privateBytes; processCount=1
            })
        }
        return $reply.result
    } finally {
        if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        $proc.Dispose()
    }
}
function Stop-Own($Process) {
    if ($null -eq $Process) { return }
    if (!$Process.HasExited) {
        $Process.CloseMainWindow() | Out-Null
        if (!$Process.WaitForExit(2500)) { $Process.Kill(); $Process.WaitForExit() }
    }
    $Process.Dispose()
}
function Assert-NoManagers {
    $managers = @(Get-Process -Name 'Morphflex','Morphflex.Tray','Morphflex.TrayBridge','Morphflex.Launcher' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq (Join-Path $payload ($_.ProcessName + '.exe')) })
    if ($managers.Count -ne 0) { throw 'A manager process from the isolated release extraction remained resident.' }
}
function Try-ShellIcon([IntPtr]$Window) {
    $taskbar = [FleetWindows]::FindWindow('Shell_TrayWnd',$null)
    if ($taskbar -eq [IntPtr]::Zero) { return }
    $clicked = $false
    foreach ($klass in @('Shell_TrayWnd','NotifyIconOverflowWindow')) {
        $surface = [FleetWindows]::FindWindow($klass,$null)
        if ($surface -eq [IntPtr]::Zero -or ![FleetWindows]::IsWindowVisible($surface)) { continue }
        $base = [Windows.Automation.AutomationElement]::FromHandle($surface)
        $nodes = $base.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)
        foreach ($node in $nodes) {
            if ($node.Current.Name -like 'MORPHFLEX*') {
                $bounds = $node.Current.BoundingRectangle
                if ($bounds.Width -ge 12 -and $bounds.Width -le 60 -and $bounds.Height -ge 12 -and $bounds.Height -le 60) {
                    [FleetWindows]::CaptureSmallRect($bounds.Left,$bounds.Top,$bounds.Width,$bounds.Height,(Join-Path $output '01-notification-icon.png'))
                    return $true
                }
            }
        }
        if ($klass -eq 'Shell_TrayWnd') {
            foreach ($node in $nodes) {
                if ($node.Current.Name -eq 'Show hidden icons') {
                    $invoke = $null
                    if ($node.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$invoke)) {
                        $invoke.Invoke()
                        Start-Sleep -Milliseconds 250
                        $clicked = $true
                    }
                    break
                }
            }
            if (!$clicked -and [FleetWindows]::OpenIconOrOverflow($Window)) { Start-Sleep -Milliseconds 300 }
        }
    }
    $iconBounds = New-Object FleetWindows+Rect
    if ([FleetWindows]::IconRect($Window,[ref]$iconBounds)) {
        $width = $iconBounds.Right - $iconBounds.Left
        $height = $iconBounds.Bottom - $iconBounds.Top
        if ($width -ge 12 -and $width -le 60 -and $height -ge 12 -and $height -le 60) {
            $crop = Join-Path $output '01-shell-icon-location.png'
            [FleetWindows]::CaptureSmallRect($iconBounds.Left,$iconBounds.Top,$width,$height,$crop)
            $sample = New-Object Drawing.Bitmap($crop)
            try {
                $orange = 0
                for ($y = 0; $y -lt $sample.Height; $y++) {
                    for ($x = 0; $x -lt $sample.Width; $x++) {
                        $pixel = $sample.GetPixel($x,$y)
                        if ($pixel.R -gt 170 -and $pixel.R -gt 1.5 * $pixel.G -and $pixel.G -gt 1.2 * $pixel.B) { $orange++ }
                    }
                }
            } finally { $sample.Dispose() }
            if ($orange -ge 5) {
                Move-Item -LiteralPath $crop -Destination (Join-Path $output '01-notification-icon.png')
                return $true
            }
        }
    }
    return $false
}

if ($DashboardIdentityOnly) {
    & $TestExecutable --seed-visual $runtime $Language empty
    if ($LASTEXITCODE -ne 0) { throw 'Dashboard identity fixture creation failed.' }
    $shell = [FleetWindows]::FindWindow('Shell_TrayWnd',$null)
    $before = @([FleetWindows]::TaskButtonRects($shell,'MORPHFLEX'))
    $dashboard = Start-Scoped 'Morphflex' $runtime
    try {
        $window = Wait-State {
            $candidate = [FleetWindows]::Dashboard((Scope $runtime))
            if ($candidate -ne [IntPtr]::Zero -and (Owner $candidate) -eq $dashboard.Id) { $candidate }
        } 'Dashboard window after early startup'
        $appId = & $TestExecutable --inspect-dashboard-identity $dashboard.Id $window.ToInt64()
        if ($LASTEXITCODE -ne 0 -or $appId -ne 'Morphflex.Dashboard') { throw 'The actual Dashboard window lacks its own Shell identity.' }
        Screenshot $dashboard.Id $window 'dashboard-identity'
        $button = Wait-State {
            $current = @([FleetWindows]::TaskButtonRects($shell,'MORPHFLEX'))
            if ($current.Count -eq ($before.Count + 1)) { $current | Where-Object { $before -notcontains $_ } | Select-Object -First 1 }
        } 'an independent MORPHFLEX button in the actual Explorer Taskbar'
        [FleetWindows]::CaptureSmallRect($button.Left,$button.Top,($button.Right-$button.Left),($button.Bottom-$button.Top),
            (Join-Path $output 'dashboard-taskbar-button.png'))
        'PASS actual Dashboard AppUserModelID Morphflex.Dashboard and separate Explorer Taskbar button'
    } finally { Stop-Own $dashboard }
    return
}

if ($ModesOnly) {
    & $TestExecutable --seed-mode-ui $runtime $Language
    if ($LASTEXITCODE -ne 0) { throw 'Could not seed the two unavailable fixture seats.' }
    $default = Bridge $runtime @{ operation='snapshot' }
    if ($default.preferences.mode -ne 'launcherOnly' -or $default.preferences.startAtSignIn -or
        $default.registeredSeats -ne 2 -or $default.runningSeats -ne 0 -or $default.standbySeats -ne 0 -or $default.otherSeats -ne 2) {
        throw 'Launcher Only or the canonical unavailable totals were incorrect.'
    }
    $blockedTray = Start-Scoped 'Morphflex.Tray' $runtime
    try { if (!$blockedTray.WaitForExit(8000)) { throw 'Launcher Only started a resident Tray.' } }
    finally { Stop-Own $blockedTray }
    Assert-NoManagers
    'PASS Launcher Only is the default and both manager and Tray are absent'
    $dash = Start-Scoped 'Morphflex' $runtime
    $modeHost = [IntPtr]::Zero
    try {
        $dashboard = Wait-State {
            $candidate = [FleetWindows]::Dashboard((Scope $runtime))
            if ($candidate -ne [IntPtr]::Zero) { $candidate }
        } 'mode fixture Dashboard'
        $fields = @{ RegisteredCount='2'; RunningCount='0'; StandbyCount='0'; OtherCount='2' }
        foreach ($field in $fields.Keys) {
            $element = Wait-State { UiId $dashboard $field } "fleet statistic $field"
            if ($element.Current.Name -ne $fields[$field]) { throw "Dashboard disagrees with the bridge on $field." }
        }
        Screenshot $dash.Id $dashboard '01-dashboard-unavailable'
        Select-UiChoice $dashboard 'Settings' -ById
        $mode = Wait-State { UiId $dashboard 'OperatingModeChoice' } 'Operating Mode in Settings'
        $mode.SetFocus()
        Screenshot $dash.Id $dashboard '02-operating-modes'
        Select-FixtureCombo $dashboard 'OperatingModeChoice' $messages.LightweightTray
        UiClick (Wait-State { UiName $dashboard $messages.StartTray } 'start the selected Tray mode')
        $null = Wait-State { UiName $dashboard $messages.TrayReady } 'complete Settings Tray startup'
        $trayProcess = Wait-State {
            $candidate = [FleetWindows]::FindWindow('Morphflex.Tray.Host.v1',('Morphflex.Tray.' + (Scope $runtime)))
            if ($candidate -ne [IntPtr]::Zero -and [FleetWindows]::Ready($candidate)) { $candidate }
        } 'Tray enabled from dashboard Settings'
        $modeHost = $trayProcess
        Callback $modeHost 0x0401
        $flyout = Wait-State {
            $candidate = [FleetWindows]::Window((Owner $modeHost),'Morphflex.Tray.Flyout.v1',$true)
            if ($candidate -ne [IntPtr]::Zero) { $candidate }
        } 'canonical unavailable Flyout'
        if ($Language -eq 'en') {
            $semantic = [Windows.Automation.AutomationElement]::FromHandle($flyout).Current.Name
            if ($semantic -notlike '*2 seats*0 running*0 standby*2 other*') { throw 'Flyout disagrees with the canonical fleet totals.' }
        }
        $showAll = if ($Language -eq 'vi') { $viTray.Standby } else { 'Show all seats' }
        UiClick (Wait-State { UiName $flyout $showAll } 'expand unavailable seats')
        Screenshot (Owner $modeHost) $flyout '03-flyout-unavailable'
        Callback $modeHost 0x0401
        $null = Wait-State { ![FleetWindows]::IsWindowVisible($flyout) } 'close fixture Flyout before Settings'
        'PASS Dashboard and Flyout report 2 registered, 0 running, 0 standby, and 2 other'

        UiClick (Wait-State { UiName $dashboard $messages.StopTray } 'stop the running Tray')
        $null = Wait-State { ![FleetWindows]::Ready($modeHost) } 'Tray stopped through Settings'
        $modeHost = [IntPtr]::Zero
        UiClick (Wait-State { UiName $dashboard $messages.StartTray } 'restart the enabled Tray')
        $modeHost = Wait-State {
            $candidate = [FleetWindows]::FindWindow('Morphflex.Tray.Host.v1',('Morphflex.Tray.' + (Scope $runtime)))
            if ($candidate -ne [IntPtr]::Zero -and [FleetWindows]::Ready($candidate)) { $candidate }
        } 'restart the explicitly enabled Tray'
        Select-FixtureCombo $dashboard 'OperatingModeChoice' $messages.DashboardOnly
        UiClick (Wait-State { UiName $dashboard $messages.Save } 'save Dashboard Only')
        $null = Wait-State { ![FleetWindows]::Ready($modeHost) } 'Dashboard Only stopped the Tray'
        $modeHost = [IntPtr]::Zero
        $saved = Bridge $runtime @{ operation='snapshot' }
        if ($saved.preferences.mode -ne 'dashboardOnly' -or $saved.preferences.startAtSignIn) { throw 'Dashboard Only did not persist.' }
        $blockedTray = Start-Scoped 'Morphflex.Tray' $runtime
        try { if (!$blockedTray.WaitForExit(8000)) { throw 'Dashboard Only started a resident Tray.' } }
        finally { Stop-Own $blockedTray }
        'PASS Settings enabled, stopped and restarted the Tray, and Dashboard Only disabled it'

        Select-UiChoice $dashboard 'Accounts' -ById
        UiClick (Wait-State { UiName $dashboard $messages.AddAiAccount } 'open unified onboarding')
        $editor = Wait-State {
            $candidate = [FleetWindows]::Named($dash.Id,$messages.AddAiAccount)
            if ($candidate -ne [IntPtr]::Zero) { $candidate }
        } 'unified onboarding dialog'
        Select-FixtureCombo $editor 'ApplicationType' 'Codex Desktop*'
        $null = Wait-State { UiName $editor $messages.CodexDesktopUnavailable } 'explain why Codex Desktop is unavailable'
        Screenshot $dash.Id $editor '04-onboarding-unavailable'
        Select-FixtureCombo $editor 'ApplicationType' 'ChatGPT*Web'
        Set-FixtureField $editor 'DisplayName' 'Account Fixture'
        $launch = Wait-State { UiId $editor 'AfterSetup' } 'optional launch'
        $launch.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
        Screenshot $dash.Id $editor '05-onboarding-web'
        UiClick (Wait-State { UiName $editor $messages.CreateAiAccount } 'create isolated environment')
        $row = Wait-State {
            $state = Bridge $runtime @{ operation='snapshot' }
            $state.seats | Where-Object alias -EQ 'AccountFixture' | Select-Object -First 1
        } 'saved onboarding environment'
        $link = Join-Path $runtime ('seats/' + $row.seatId.Replace('-','') + '/shortcuts/Launch.lnk')
        if (!(Test-Path -LiteralPath $link)) { throw 'Onboarding did not produce the independent launcher shortcut.' }
        'PASS provider-first onboarding created an unverified account, a Web environment, and its launcher shortcut'
        $null = [FleetWindows]::PostMessage($dashboard,16,[IntPtr]::Zero,[IntPtr]::Zero)
        if (!$dash.WaitForExit(8000)) { throw 'Dashboard Only did not exit the manager.' }
        Assert-NoManagers
        'PASS Dashboard Only leaves zero manager processes after close'
    } finally {
        if ($modeHost -ne [IntPtr]::Zero) { $null = [FleetWindows]::PostMessage($modeHost,16,[IntPtr]::Zero,[IntPtr]::Zero) }
        Stop-Own $dash
    }
    return
}

if ($TaskbarOnly) {
    $ids = (& $TestExecutable --seed-taskbar $runtime) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or @($ids).Count -ne 2) { throw 'Two sealed Taskbar fixture seats are required.' }
    $launchFootprints = @()
    $surface = [FleetWindows]::FindWindow('Shell_TrayWnd',$null)
    $previous = @([FleetWindows]::TaskButtonRects($surface,'Brave'))
    $baselineCount = $previous.Count
    $added = @()
    try {
        foreach ($id in $ids) {
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $launcher = Start-Scoped 'Morphflex.Launcher' $runtime "launch --seat $id"
            $peak = @{ workingSetBytes=0; privateBytes=$null; privateWorkingSetBytes=$null }
            try {
                while (!$launcher.HasExited -and $clock.ElapsedMilliseconds -lt 8000) {
                    Observe-ProcessPeak $launcher $peak
                    Start-Sleep -Milliseconds 15
                }
                if (!$launcher.HasExited -or $launcher.ExitCode) { throw 'Launcher Mode fixture did not exit successfully.' }
                $launchFootprints += [pscustomobject]@{
                    executable='Morphflex.Launcher';sampledPeakWorkingSetBytes=$peak.workingSetBytes;elapsedMs=$clock.ElapsedMilliseconds
                    privateWorkingSetBytes=$peak.privateWorkingSetBytes;privateBytes=$peak.privateBytes;processCount=1
                }
            } finally { Stop-Own $launcher }
            $null = Wait-State {
                $state = & $TestExecutable --inspect-taskbar $runtime $id | ConvertFrom-Json
                if ($state.target.Status -eq 'available') { $state }
            } 'verified fixture browser window after Launcher exit'
            for ($attempt = 0; $attempt -lt 10; $attempt++) {
                $after = @([FleetWindows]::TaskButtonRects($surface,'Brave'))
                $new = @($after | Where-Object { $previous -notcontains $_ })
                $missing = @($previous | Where-Object { $after -notcontains $_ })
                if ($new.Count -eq 1 -and $missing.Count -eq 0) {
                    $added += $new[0]
                    $previous = $after
                    break
                }
                Start-Sleep -Milliseconds 125
            }
        }
        $readings = @()
        $shellButtons = 0
        foreach ($i in 0..1) {
            $id = $ids[$i]
            $info = Wait-State {
                $state = & $TestExecutable --inspect-taskbar $runtime $id | ConvertFrom-Json
                if ($state.target.Status -eq 'available') { $state }
            } "verified window for fixture seat $($i + 1)"
            $readings += $info
            $window = [IntPtr][long]$info.target.WindowHandle
            if ((Owner $window) -ne $info.target.ProcessId) { throw 'Taskbar fixture window changed before capture.' }
            Screenshot $info.target.ProcessId $window "provider-window-$($i + 1)"

            $word = if ($i -eq 0) { 'morphflex-taskbar-one.invalid' } else { 'morphflex-taskbar-two.invalid' }
            if ($surface -eq [IntPtr]::Zero) { continue }
            $captured = $false
            foreach ($taskbarRoot in @($surface, [FleetWindows]::TaskList($surface))) {
                if ($taskbarRoot -eq [IntPtr]::Zero) { continue }
                $base = [Windows.Automation.AutomationElement]::FromHandle($taskbarRoot)
                foreach ($node in $base.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)) {
                    if ($node.Current.Name -notlike "*$word*") { continue }
                    $box = $node.Current.BoundingRectangle
                    if ($box.Width -lt 12 -or $box.Width -gt 250 -or $box.Height -lt 12 -or $box.Height -gt 65) { continue }
                    [FleetWindows]::CaptureSmallRect($box.Left,$box.Top,$box.Width,$box.Height,
                        (Join-Path $output "shell-taskbar-seat-$($i + 1).png"))
                    $shellButtons++
                    $captured = $true
                    break
                }
                if ($captured) { break }
            }
            if (!$captured) {
                $byTitle = @([FleetWindows]::TaskButtonRects($surface,$word))
                $now = @([FleetWindows]::TaskButtonRects($surface,'Brave'))
                $rect = if ($byTitle.Count -eq 1) { $byTitle[0] }
                    elseif ($added.Count -eq 2 -and $now.Count -eq ($baselineCount + 2) -and
                            $now -contains $added[0] -and $now -contains $added[1]) { $added[$i] }
                if ($null -eq $rect) { continue }
                [FleetWindows]::CaptureSmallRect($rect.Left,$rect.Top,($rect.Right - $rect.Left),($rect.Bottom - $rect.Top),
                    (Join-Path $output "shell-taskbar-seat-$($i + 1).png"))
                $shellButtons++
            }
        }
        $differentIds = $readings[0].appId -and $readings[1].appId -and $readings[0].appId -cne $readings[1].appId
        Assert-NoManagers
        $beforeRestart = Bridge $runtime @{ operation='snapshot'; includeResources=$true }
        if ($beforeRestart.preferences.mode -ne 'launcherOnly' -or $beforeRestart.runningSeats -ne 2 -or
            $beforeRestart.resources.measuredJobs -ne 2) { throw 'Two owned jobs did not outlive all manager processes.' }
        $reopened = Start-Scoped 'Morphflex' $runtime
        try {
            $window = Wait-State {
                $candidate = [FleetWindows]::Dashboard((Scope $runtime))
                if ($candidate -ne [IntPtr]::Zero) { $candidate }
            } 'reopen Dashboard with two verified jobs'
            $null = Wait-State {
                $count = UiId $window 'RunningCount'
                if ($count -and $count.Current.Name -eq '2') { $count }
            } 'Dashboard recovers both Launcher Only jobs'
            $null = [FleetWindows]::PostMessage($window,16,[IntPtr]::Zero,[IntPtr]::Zero)
            if (!$reopened.WaitForExit(8000)) { throw 'Closing the Launcher Only Dashboard left it resident.' }
        } finally { Stop-Own $reopened }
        Assert-NoManagers
        $recovered = Bridge $runtime @{ operation='snapshot'; includeResources=$true }
        if ($recovered.runningSeats -ne 2 -or $recovered.resources.measuredJobs -ne 2 -or
            @(Compare-Object @($beforeRestart.seats.sessionId) @($recovered.seats.sessionId)).Count) {
            throw 'Manager restart changed the verified session identities.'
        }
        'PASS two Brave windows and jobs survived zero resident managers and Dashboard restart'
        if ($shellButtons -eq 2 -and $added.Count -eq 2) {
            $pair = @($added | Sort-Object Left)
            if ($pair[0].Top -eq $pair[1].Top -and $pair[0].Bottom -eq $pair[1].Bottom -and
                $pair[1].Left -ge $pair[0].Right -and $pair[1].Left - $pair[0].Right -le 2) {
                [FleetWindows]::CaptureSmallRect($pair[0].Left,$pair[0].Top,($pair[1].Right - $pair[0].Left),
                    ($pair[0].Bottom - $pair[0].Top),(Join-Path $output 'shell-taskbar-live-pair.png'))
            }
        }
        $activated = 0
        $null = Bridge $runtime @{ operation='setPreferences'; preferences=@{ mode='lightweightTray' } }
        $seatTray = Start-Scoped 'Morphflex.Tray' $runtime
        $seatTrayHost = [IntPtr]::Zero
        try {
            $seatTrayHost = Wait-State {
                $candidate = [FleetWindows]::Window($seatTray.Id,'Morphflex.Tray.Host.v1',$false)
                if ($candidate -ne [IntPtr]::Zero -and [FleetWindows]::Ready($candidate)) { $candidate }
            } 'Taskbar fixture Tray registration'
            foreach ($i in 0..1) {
                Callback $seatTrayHost 0x0401
                $seatFlyout = Wait-State {
                    $candidate = [FleetWindows]::Window($seatTray.Id,'Morphflex.Tray.Flyout.v1',$true)
                    if ($candidate -ne [IntPtr]::Zero) { $candidate }
                } 'open Taskbar fixture Flyout'
                $alias = if ($i -eq 0) { 'taskbar-one' } else { 'taskbar-two' }
                $null = Wait-State { [FleetWindows]::SelectFixtureSeat($seatTray.Id,$seatFlyout,$alias) } 'select owned Brave seat'
                $null = Wait-State {
                    $control = UiName $seatFlyout 'Activate'
                    if ($control -and $control.Current.IsEnabled) { $control }
                } 'enable verified seat activation'
                if (![FleetWindows]::ClickOwnedControl($seatTray.Id,$seatFlyout,105)) {
                    throw 'The fixture Activate button was not directly clickable.'
                }
                $expected = [IntPtr][long]$readings[$i].target.WindowHandle
                $null = Wait-State { [FleetWindows]::GetForegroundWindow() -eq $expected } 'activate the exact Brave fixture window' 3000
                $activated++
                $null = Wait-State { ![FleetWindows]::IsWindowVisible($seatFlyout) } 'dismiss after verified activation'
            }
        } catch { Write-Warning $_.Exception.Message }
        finally {
            if ($seatTrayHost -ne [IntPtr]::Zero -and !$seatTray.HasExited) {
                $null = [FleetWindows]::PostMessage($seatTrayHost,16,[IntPtr]::Zero,[IntPtr]::Zero)
                $null = $seatTray.WaitForExit(4000)
            }
            Stop-Own $seatTray
        }
        $result = [pscustomobject]@{
            verifiedWindowCount=$readings.Count; shellButtonsCaptured=$shellButtons; distinctAppUserModelIds=[bool]$differentIds
            baselineBraveButtons=$baselineCount; additionalBraveButtonsObserved=$added.Count; trayWindowActivations=$activated
            launcherOnlyResidentManagers=0; jobsRecoveredAfterRestart=$recovered.resources.measuredJobs
            isolatedAiWorkingSetBytes=$recovered.resources.managedWorkingSetBytes
            appIds=@($readings | ForEach-Object appId); launcher=$launchFootprints
        }
        $result | ConvertTo-Json -Depth 5 | Tee-Object -FilePath (Join-Path $output 'taskbar-observations.json')
    } finally {
        $reviewed = Bridge $runtime @{ operation='previewHibernate' } -AllowFailure
        if ($reviewed.sessions) {
            $exact = @($reviewed.sessions | ForEach-Object { @{ seatId=$_.seatId;sessionId=$_.sessionId } })
            $null = Bridge $runtime @{ operation='hibernate';reviewed=$exact } -AllowFailure
        }
        & $TestExecutable --stop-taskbar-fixtures $runtime
    }
    return
}

$tray = $null
$dash = $null
$emptyTray = $null
$trayHost = [IntPtr]::Zero
$fixtureWindows = @()
try {
    & $TestExecutable --seed-visual $runtime $Language populated
    if ($LASTEXITCODE -ne 0) { throw 'Native tray fixture creation failed.' }
    $null = Bridge $runtime @{ operation='setPreferences'; preferences=@{ mode='lightweightTray' } }
    $started = [Diagnostics.Stopwatch]::StartNew()
    $tray = Start-Scoped 'Morphflex.Tray' $runtime
    $trayHost = Wait-State {
        $candidate = [FleetWindows]::Window($tray.Id,'Morphflex.Tray.Host.v1',$false)
        if ($candidate -ne [IntPtr]::Zero -and [FleetWindows]::Ready($candidate)) { $candidate }
    } 'Shell notification icon registration'
    "PASS Tray registered in $($started.ElapsedMilliseconds) ms"
    $duplicate = Start-Scoped 'Morphflex.Tray' $runtime
    try {
        if (!$duplicate.WaitForExit(3500) -or $duplicate.ExitCode) { throw 'Single instance check failed.' }
        'PASS same runtime starts only one Tray'
    } finally { Stop-Own $duplicate }
    if (!$VisualOnly) {
        Start-Sleep -Milliseconds 800
        Sample 'tray-resident' $tray
        $null = Bridge $runtime @{ operation='snapshot'; includeResources=$true }
    }
    if (Try-ShellIcon $trayHost) { 'CAPTURE notification icon from Explorer' }
    else { 'NOT TESTED isolated Shell icon crop; registration was confirmed by the Tray handshake.' }
    Start-Sleep -Milliseconds ([FleetWindows]::GetDoubleClickTime() + 75)
    $unexpected = [FleetWindows]::Window($tray.Id,'Morphflex.Tray.Flyout.v1',$true)
    if ($unexpected -ne [IntPtr]::Zero) {
        Callback $trayHost 0x0401
        $null = Wait-State { ![FleetWindows]::IsWindowVisible($unexpected) } 'dismiss icon-inspection Flyout'
    }

    Callback $trayHost 0x0202
    $flyout = Wait-State {
        $window = [FleetWindows]::Window($tray.Id,'Morphflex.Tray.Flyout.v1',$true)
        if ($window -ne [IntPtr]::Zero) { $window }
    } 'single notification click opens Flyout'
    Start-Sleep -Milliseconds 700
    Screenshot $tray.Id $flyout '02-flyout-active'
    if (!$VisualOnly) { Sample 'tray-visible' $tray }
    $standby = if ($Language -eq 'vi') { $viTray.Standby } else { 'Show all seats' }
    UiClick (Wait-State { UiName $flyout $standby } 'standby control')
    Screenshot $tray.Id $flyout '03-flyout-standby'
    if (![FleetWindows]::SelectFixtureSeat($tray.Id,$flyout,'ChatGPT-Writing')) { throw 'Could not select the fixture with unavailable quota.' }
    Screenshot $tray.Id $flyout '09-quota-unavailable'
    $hibernate = if ($Language -eq 'vi') { $viTray.Hibernate } else { 'Close All Sessions' }
    UiClick (Wait-State { UiName $flyout $hibernate } 'Hibernate review entry')
    $confirm = if ($Language -eq 'vi') { $viTray.Approve } else { 'Request graceful close' }
    $null = Wait-State { UiName $flyout $confirm } 'review confirmation with exact sessions'
    Screenshot $tray.Id $flyout '04-hibernate-review'
    $back = if ($Language -eq 'vi') { $viTray.Back } else { 'Back' }
    UiClick (Wait-State { UiName $flyout $back } 'cancel review')
    Callback $trayHost 0x0401
    $null = Wait-State { ![FleetWindows]::IsWindowVisible($flyout) } 'toggle dismisses Flyout'
    Callback $trayHost 0x0401
    $null = Wait-State { [FleetWindows]::IsWindowVisible($flyout) } 'open Flyout for Escape'
    $null = [FleetWindows]::PostMessage($flyout,0x0100,[IntPtr]27,[IntPtr]::Zero)
    $null = Wait-State { ![FleetWindows]::IsWindowVisible($flyout) } 'Escape dismisses Flyout'
    'PASS Flyout Escape dismissal'

    Callback $trayHost 0x007B
    $menu = Wait-State {
        $window = [FleetWindows]::Window($tray.Id,'#32768',$true)
        if ($window -ne [IntPtr]::Zero) { $window }
    } 'native popup menu'
    Screenshot $tray.Id $menu '05-tray-context-menu'
    $null = [FleetWindows]::PostMessage($menu,0x0100,[IntPtr]27,[IntPtr]::Zero)
    $null = Wait-State { ![FleetWindows]::IsWindowVisible($menu) } 'menu dismissed with Escape'

    Callback $trayHost 0x0202
    Callback $trayHost 0x0203
    $dashboard = Wait-State {
        $window = [FleetWindows]::Dashboard((Scope $runtime))
        if ($window -ne [IntPtr]::Zero) { $window }
    } 'double notification click opens scoped Dashboard'
    $dash = [Diagnostics.Process]::GetProcessById((Owner $dashboard))
    Start-Sleep -Milliseconds ([FleetWindows]::GetDoubleClickTime() + 60)
    if ([FleetWindows]::IsWindowVisible($flyout)) { throw 'Double-click left an unwanted Flyout.' }
    Screenshot $dash.Id $dashboard '06-dashboard-opened-from-tray'

    UiClick (Wait-State { UiName $dashboard $messages.SeatActionsLabel } 'dashboard seat actions')
    $appearance = Wait-State { UiName $dashboard $messages.SeatAppearance } 'seat appearance command'
    UiClick $appearance
    $editor = Wait-State {
        $window = [FleetWindows]::Named($dash.Id,$messages.SeatAppearance)
        if ($window -ne [IntPtr]::Zero) { $window }
    } 'appearance editor window'
    $beforeAppearance = Bridge $runtime @{operation='snapshot'}
    $firstSeat = $beforeAppearance.seats | Where-Object alias -eq 'ChatGPT-Writing' | Select-Object -First 1
    Set-FixtureField $editor 'Alias' 'Taskbar-Demo'
    Set-FixtureField $editor 'Badge' 'FX'
    Set-FixtureField $editor 'AppearanceBorder' '#F97316'
    Set-FixtureField $editor 'AppearanceAccent' '#223455'
    $checkbox = Wait-State { UiId $editor 'ShowAppearanceBadge' } 'badge checkbox'
    $checkbox.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    Screenshot $dash.Id $editor '07-appearance-with-taskbar-preview'
    UiClick (Wait-State { UiName $editor $messages.Save } 'save customized appearance')
    $null = Wait-State { ![FleetWindows]::IsWindowVisible($editor) } 'appearance editor closed'
    $verified = Wait-State {
        $stored = Bridge $runtime @{operation='snapshot'}
        $stored.seats | Where-Object alias -eq 'Taskbar-Demo' | Select-Object -First 1
    } 'persisted seat appearance alias'
    if (!$firstSeat -or $verified.seatId -ne $firstSeat.seatId -or $verified.badge -ne 'FX') { throw 'Appearance changed the seat identity or failed to persist the badge.' }
    $seatIco = Join-Path $runtime ("seats/" + $verified.seatId.Replace('-','') + '/icons/Seat.ico')
    $bytes = [IO.File]::ReadAllBytes($seatIco)
    if ([BitConverter]::ToUInt16($bytes,4) -ne 7) { throw 'Seat icon did not contain all seven sizes.' }
    'PASS appearance editor persisted badge and alias under the same seat ID and generated a seven-frame ICO'

    if (!$VisualOnly) {
        Start-Sleep -Seconds 4
        Sample 'dashboard-with-tray' $dash
        $tray.Refresh()
        $dash.Refresh()
        $dashPrivate = [FleetWindows]::PrivateWorkingSet($dash.Handle,$dash.WorkingSet64)
        $trayPrivate = [FleetWindows]::PrivateWorkingSet($tray.Handle,$tray.WorkingSet64)
        $measurements.Add([pscustomobject]@{
            scenario='dashboard-plus-tray';workingSetBytes=$dash.WorkingSet64 + $tray.WorkingSet64
            privateBytes=$dash.PrivateMemorySize64 + $tray.PrivateMemorySize64; processCount=2
            privateWorkingSetBytes=if ($dashPrivate -ge 0 -and $trayPrivate -ge 0) { $dashPrivate + $trayPrivate } else { $null }
        })
        $null = Bridge $runtime @{ operation='setPreferences'; preferences=@{ closeBehavior='tray' } }
        if (!$dash.CloseMainWindow() -or !$dash.WaitForExit(8000)) { throw 'Close-to-Tray did not release the Dashboard process.' }
        if ($tray.HasExited -or ![FleetWindows]::Ready($trayHost)) { throw 'Tray was lost after Dashboard release.' }
        'PASS Tray mode released Dashboard process and retained notification icon'
        $dash.Dispose()
        $dash = $null

        $shellRecovery = [FleetWindows]::RegisterWindowMessage('TaskbarCreated')
        $null = [FleetWindows]::PostMessage($trayHost,$shellRecovery,[IntPtr]::Zero,[IntPtr]::Zero)
        Start-Sleep -Milliseconds 200
        if (![FleetWindows]::Ready($trayHost)) { throw 'TaskbarCreated icon re-registration failed.' }
        'PASS production shell callback re-registered the icon after synthetic TaskbarCreated'

        $tray.Refresh()
        $beforeCycles = $tray.WorkingSet64
        $cycleTimes = @()
        for ($i = 0; $i -lt 25; $i++) {
            $cycle = [Diagnostics.Stopwatch]::StartNew()
            Callback $trayHost 0x0401
            $null = Wait-State { [FleetWindows]::IsWindowVisible($flyout) } 'cycle open'
            $cycleTimes += $cycle.ElapsedMilliseconds
            Callback $trayHost 0x0401
            $null = Wait-State { ![FleetWindows]::IsWindowVisible($flyout) } 'cycle close'
        }
        $tray.Refresh()
        $measurements.Add([pscustomobject]@{
            scenario='25-flyout-cycles'; beforeWorkingSetBytes=$beforeCycles; afterWorkingSetBytes=$tray.WorkingSet64
            maximumOpenMs=($cycleTimes | Measure-Object -Maximum).Maximum; meanOpenMs=($cycleTimes | Measure-Object -Average).Average
        })
        'PASS 25 production Flyout open and close cycles'
        $beforeExit = Bridge $runtime @{ operation='snapshot' }
        $null = [FleetWindows]::PostMessage($trayHost,16,[IntPtr]::Zero,[IntPtr]::Zero)
        if (!$tray.WaitForExit(4000)) { throw 'Tray did not exit.' }
        $afterExit = Bridge $runtime @{ operation='snapshot' }
        if ($beforeExit.runningSeats -lt 1 -or $afterExit.runningSeats -ne $beforeExit.runningSeats) { throw 'Tray exit changed independent managed sessions.' }
        'PASS Tray exit preserved active owned fixture'
    }

    $emptyRoot = Join-Path $fixture 'empty-runtime'
    & $TestExecutable --seed-visual $emptyRoot $Language empty
    if ($LASTEXITCODE -ne 0) { throw 'Empty fixture setup failed.' }
    $null = Bridge $emptyRoot @{ operation='setPreferences'; preferences=@{ mode='lightweightTray' } }
    $emptyTray = Start-Scoped 'Morphflex.Tray' $emptyRoot
    $emptyHost = Wait-State {
        $window = [FleetWindows]::Window($emptyTray.Id,'Morphflex.Tray.Host.v1',$false)
        if ($window -ne [IntPtr]::Zero -and [FleetWindows]::Ready($window)) { $window }
    } 'empty fixture host'
    Callback $emptyHost 0x0401
    $emptyView = Wait-State {
        $window = [FleetWindows]::Window($emptyTray.Id,'Morphflex.Tray.Flyout.v1',$true)
        if ($window -ne [IntPtr]::Zero) { $window }
    } 'empty fixture Flyout'
    Start-Sleep -Milliseconds 700
    Screenshot $emptyTray.Id $emptyView '08-empty-fleet'
    $null = [FleetWindows]::PostMessage($emptyHost,16,[IntPtr]::Zero,[IntPtr]::Zero)
    $null = $emptyTray.WaitForExit(3500)
} finally {
    if (Test-Path -LiteralPath $runtime) { [IO.File]::WriteAllText((Join-Path $runtime 'visual-exit'),'done') }
    if ($dash -and !$dash.HasExited) { $null = Bridge $runtime @{ operation='setPreferences'; preferences=@{ closeBehavior='close' } } -AllowFailure }
    if ($trayHost -ne [IntPtr]::Zero -and $tray -and !$tray.HasExited) {
        $null = [FleetWindows]::PostMessage($trayHost,16,[IntPtr]::Zero,[IntPtr]::Zero)
        $null = $tray.WaitForExit(3500)
    }
    Stop-Own $dash
    Stop-Own $tray
    Stop-Own $emptyTray
    if ($measurements.Count) { $measurements.ToArray() | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $output 'native-measurements.json') -Encoding UTF8 }
}
