using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

internal static class TrayIntegration
{
    public static string Executable => Path.Combine(AppContext.BaseDirectory, "Morphflex.Tray.exe");
    public static bool Available => File.Exists(Executable) &&
        File.Exists(Path.Combine(AppContext.BaseDirectory, "Morphflex.TrayBridge.exe"));

    public static void MarkDashboard(Window window, RuntimePaths paths)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var property = "Morphflex.Dashboard." + paths.RuntimeScope;
        if (SetProp(handle, property, new IntPtr(1)))
            window.Closed += (_, _) => RemoveProp(handle, property);
    }

    public static async Task<bool> StartAndConfirmAsync(RuntimePaths paths, CancellationToken cancellation)
    {
        if (!Available) return false;
        if (IsReady(paths)) return true;
        var start = new ProcessStartInfo(Executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--root");
        start.ArgumentList.Add(paths.Root);
        using var process = Process.Start(start);
        for (int i = 0; i < 45; i++)
        {
            await Task.Delay(100, cancellation);
            if (IsReady(paths)) return true;
            if (process?.HasExited == true && process.ExitCode != 0) return false;
        }
        return false;
    }

    private static bool IsReady(RuntimePaths paths)
    {
        var handle = FindHost(paths);
        using var process = OpenVerifiedHost(handle);
        return process is not null && SendMessageTimeout(handle, 0x800B, IntPtr.Zero, IntPtr.Zero, 0x0002, 100, out IntPtr ready) != IntPtr.Zero &&
            ready == new IntPtr(1);
    }

    public static async Task<bool> StopAndConfirmAsync(RuntimePaths paths, CancellationToken cancellation)
    {
        var handle = FindHost(paths);
        if (handle == IntPtr.Zero) return true;
        using var process = OpenVerifiedHost(handle);
        if (process is null) return FindHost(paths) == IntPtr.Zero;
        if (GetWindowThreadProcessId(handle, out int owner) == 0 || owner != process.Id) return process.HasExited;
        if (!PostMessage(handle, 0x0010, IntPtr.Zero, IntPtr.Zero)) return process.HasExited;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return false; }
        return FindHost(paths) == IntPtr.Zero;
    }

    private static IntPtr FindHost(RuntimePaths paths) => FindWindow("Morphflex.Tray.Host.v1", "Morphflex.Tray." + paths.RuntimeScope);

    private static Process? OpenVerifiedHost(IntPtr handle)
    {
        if (handle == IntPtr.Zero || GetWindowThreadProcessId(handle, out int pid) == 0) return null;
        Process? process = null;
        try
        {
            process = Process.GetProcessById(pid);
            if (StringComparer.OrdinalIgnoreCase.Equals(process.MainModule?.FileName, Executable)) return process;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process?.Dispose();
        return null;
    }

    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern bool SetProp(IntPtr window, string name, IntPtr value);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern IntPtr RemoveProp(IntPtr window, string name);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string windowClass, string title);
    [DllImport("user32")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
}
