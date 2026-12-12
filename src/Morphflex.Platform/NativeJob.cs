using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Morphflex.Core;

namespace Morphflex.Platform;

internal static class NativeJob
{
    private const uint QueryJob = 4;
    private const uint ExtendedStartup = 0x00080000;
    private const uint NewConsole = 0x00000010;
    private const uint UnicodeEnvironment = 0x00000400;
    private const uint QueryProcess = 0x1000;
    private const int ErrorFileNotFound = 2;
    private const int MoreData = 234;

    internal sealed class Handle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public Handle() : base(true) { }
        protected override bool ReleaseHandle() => CloseHandle(handle);
    }

    public static Handle New(string name)
    {
        var result = CreateJobObject(IntPtr.Zero, name);
        var code = Marshal.GetLastPInvokeError();
        if (!result.IsInvalid && code != 183) return result;
        result.Dispose();
        throw new Win32Exception(code);
    }

    public static Handle? Open(string name)
    {
        var result = OpenJobObject(QueryJob, false, name);
        if (!result.IsInvalid) return result;
        var error = Marshal.GetLastPInvokeError();
        result.Dispose();
        if (error == ErrorFileNotFound) return null;
        throw new Win32Exception(error);
    }

    public static (int Pid, long Created) Start(Handle job, LaunchPlan plan)
    {
        var command = CommandLine(new[] { plan.Executable }.Concat(plan.Arguments));
        var env = string.Concat(plan.Environment.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Key + "=" + pair.Value + '\0')) + "\0";
        IntPtr size = IntPtr.Zero;
        InitializeProcThreadAttributeList(IntPtr.Zero, 2, 0, ref size);
        var attributes = Marshal.AllocHGlobal(size);
        var initialized = false;
        var handleBuffer = IntPtr.Zero;
        var inheritedBuffer = IntPtr.Zero;
        var nativeEnvironment = IntPtr.Zero;
        try
        {
            if (!InitializeProcThreadAttributeList(attributes, 2, 0, ref size)) ThrowLast();
            initialized = true;
            handleBuffer = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(handleBuffer, job.DangerousGetHandle());
            if (!UpdateProcThreadAttribute(attributes, 0, new IntPtr(0x0002000D),
                handleBuffer, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero)) ThrowLast();
            var current = GetCurrentProcess();
            if (!DuplicateHandle(current, job, current, out var queryLease, QueryJob, true, 0)) ThrowLast();
            using (queryLease)
            {
                inheritedBuffer = Marshal.AllocHGlobal(IntPtr.Size);
                Marshal.WriteIntPtr(inheritedBuffer, queryLease.DangerousGetHandle());
                if (!UpdateProcThreadAttribute(attributes, 0, new IntPtr(0x00020002),
                    inheritedBuffer, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero)) ThrowLast();
                nativeEnvironment = Marshal.StringToHGlobalUni(env);
                var startup = new ExtendedStartupInfo
                {
                    Base = new Startup { Size = Marshal.SizeOf<ExtendedStartupInfo>() },
                    Attributes = attributes
                };
                if (!CreateProcess(plan.Executable, new StringBuilder(command), IntPtr.Zero, IntPtr.Zero, true,
                    ExtendedStartup | UnicodeEnvironment | (plan.NewConsole ? NewConsole : 0), nativeEnvironment,
                    plan.WorkingDirectory, ref startup, out var process)) ThrowLast();
                try
                {
                    if (!GetProcessTimes(process.Process, out var start, out _, out _, out _)) ThrowLast();
                    return (process.ProcessId, start);
                }
                finally
                {
                    CloseHandle(process.Thread);
                    CloseHandle(process.Process);
                    GC.KeepAlive(queryLease);
                }
            }
        }
        finally
        {
            if (initialized) DeleteProcThreadAttributeList(attributes);
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(handleBuffer);
            Marshal.FreeHGlobal(inheritedBuffer);
            Marshal.FreeHGlobal(nativeEnvironment);
            GC.KeepAlive(job);
        }
    }

    public static string CommandLine(IEnumerable<string> arguments) => string.Join(' ', arguments.Select(Quote));

    private static string Quote(string argument)
    {
        var quoted = new StringBuilder("\"");
        int slashes = 0;
        foreach (char ch in argument)
        {
            if (ch == '\\') { slashes++; continue; }
            quoted.Append('\\', ch == '"' ? slashes * 2 + 1 : slashes).Append(ch);
            slashes = 0;
        }
        return quoted.Append('\\', slashes * 2).Append('"').ToString();
    }

    public static int[] Members(Handle job)
    {
        for (int capacity = 32; capacity <= 8192; capacity *= 2)
        {
            int bytes = 8 + IntPtr.Size * capacity;
            var buffer = Marshal.AllocHGlobal(bytes);
            try
            {
                if (QueryInformationJobObject(job, 3, buffer, bytes, out _))
                {
                    int count = Marshal.ReadInt32(buffer, 4);
                    if (count < 0 || count > capacity) throw new InputException("Unexpected job membership result.");
                    var ids = new int[count];
                    for (int i = 0; i < count; i++) ids[i] = checked((int)Marshal.ReadIntPtr(buffer, 8 + i * IntPtr.Size));
                    return ids;
                }
                if (Marshal.GetLastPInvokeError() != MoreData) ThrowLast();
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new InputException("This session exceeds the supported process count.");
    }

    public static ResourceSample Measure(Handle job)
    {
        long working = 0, privateBytes = 0;
        int sampled = 0;
        var pids = Members(job);
        foreach (var pid in pids)
        {
            using var native = OpenProcess(QueryProcess, false, pid);
            if (native.IsInvalid || !IsProcessInJob(native, job, out var belongs) || !belongs) continue;
            try
            {
                using var process = Process.GetProcessById(pid);
                long ws = process.WorkingSet64;
                long pb = process.PrivateMemorySize64;
                working += ws;
                privateBytes += pb;
                sampled++;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { }
        }
        var info = Marshal.AllocHGlobal(48);
        try
        {
            if (!QueryInformationJobObject(job, 1, info, 48, out _)) ThrowLast();
            return new(pids.Length, working, privateBytes, TimeSpan.FromTicks(Marshal.ReadInt64(info) +
                Marshal.ReadInt64(info, 8)), pids.Length == sampled);
        }
        finally { Marshal.FreeHGlobal(info); }
    }

    public static bool MatchesRoot(Session session)
    {
        if (session.RootPid is not { } pid || session.CreationFileTime is not { } created) return false;
        using var handle = OpenProcess(QueryProcess, false, pid);
        if (handle.IsInvalid || !GetProcessTimes(handle, out long actual, out long exited, out _, out _) ||
            actual != created || exited != 0) return false;
        var executable = new StringBuilder(32768);
        int size = executable.Capacity;
        return QueryFullProcessImageName(handle, 0, executable, ref size) &&
            StringComparer.OrdinalIgnoreCase.Equals(executable.ToString(), session.Executable);
    }

    public static int CloseWindows(Handle job)
    {
        int count = 0;
        VisitVisibleWindows(job, (window, _, _) =>
        {
            if (PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero)) count++;
            return true;
        });
        return count;
    }

    public static TrayActivationTarget FindActivationTarget(Handle job)
    {
        TrayActivationTarget? target = null;
        VisitVisibleWindows(job, (window, pid, native) =>
        {
            if (!GetProcessTimes(native, out long start, out long exited, out _, out _) || exited != 0) return true;
            target = new("available", window.ToInt64().ToString(CultureInfo.InvariantCulture),
                pid, start.ToString(CultureInfo.InvariantCulture));
            return false;
        });
        return target ?? new("no-owned-window");
    }

    public static bool TryActivate(TrayActivationTarget target)
    {
        var window = VerifiedWindow(target);
        if (window == IntPtr.Zero) return false;
        if (IsIconic(window)) ShowWindowAsync(window, 9);
        return SetForegroundWindow(window);
    }

    public static IntPtr VerifiedWindow(TrayActivationTarget target)
    {
        if (target.Status != "available" || target.ProcessId is not { } pid ||
            !long.TryParse(target.WindowHandle, NumberStyles.None, CultureInfo.InvariantCulture, out long hwnd) ||
            !long.TryParse(target.ProcessStartFileTime, NumberStyles.None, CultureInfo.InvariantCulture, out long created))
            return IntPtr.Zero;
        using var process = OpenProcess(QueryProcess, false, pid);
        if (process.IsInvalid || !GetProcessTimes(process, out long actual, out long exited, out _, out _) ||
            exited != 0 || actual != created) return IntPtr.Zero;
        var window = new IntPtr(hwnd);
        return GetWindowThreadProcessId(window, out int owner) != 0 && owner == pid && IsWindowVisible(window) ? window : IntPtr.Zero;
    }

    private static void VisitVisibleWindows(Handle job, Func<IntPtr, int, Handle, bool> visit)
    {
        var ids = Members(job).ToHashSet();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window)) return true;
            GetWindowThreadProcessId(window, out int pid);
            if (!ids.Contains(pid)) return true;
            using var native = OpenProcess(QueryProcess, false, pid);
            if (native.IsInvalid || !IsProcessInJob(native, job, out bool belongs) || !belongs) return true;
            GetWindowThreadProcessId(window, out int current);
            return current != pid || visit(window, pid, native);
        }, IntPtr.Zero);
    }

    private static void ThrowLast() => throw new Win32Exception(Marshal.GetLastPInvokeError());

    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size;
        private IntPtr reserved, desktop, title;
        private int x, y, xSize, ySize, xCount, yCount, fill, flags;
        private short show, reservedSize;
        private IntPtr padding, input, output, error;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedStartupInfo { public Startup Base; public IntPtr Attributes; }
    private delegate bool WindowCallback(IntPtr window, IntPtr parameter);

    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)] private static extern Handle CreateJobObject(IntPtr attr, string name);
    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)] private static extern Handle OpenJobObject(uint access, bool inherit, string name);
    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)] private static extern bool CreateProcess(string exe, StringBuilder command,
        IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string directory, ref ExtendedStartupInfo startup, out ProcessInfo process);
    [DllImport("kernel32", SetLastError=true)] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32", SetLastError=true)] private static extern bool UpdateProcThreadAttribute(IntPtr list,
        uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
    [DllImport("kernel32")] private static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", SetLastError=true)] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32", SetLastError=true)]
    private static extern bool GetProcessTimes(Handle process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(Handle process, uint flags, StringBuilder exe, ref int size);
    [DllImport("kernel32")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32", SetLastError=true)] private static extern bool DuplicateHandle(IntPtr source, Handle handle,
        IntPtr target, out Handle lease, uint access, bool inherit, uint flags);
    [DllImport("kernel32", SetLastError=true)] private static extern bool QueryInformationJobObject(Handle job, int infoClass, IntPtr info, int size, out int returned);
    [DllImport("kernel32", SetLastError=true)] private static extern Handle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32", SetLastError=true)] private static extern bool IsProcessInJob(Handle process, Handle job, out bool belongs);
    [DllImport("kernel32", SetLastError=true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32")] private static extern bool EnumWindows(WindowCallback callback, IntPtr param);
    [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint msg, IntPtr wparam, IntPtr lparam);
}
