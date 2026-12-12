using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Morphflex.Core;

namespace Morphflex.Platform;

public static class Shortcuts
{
    public const string ManagerAppId = "Morphflex.Dashboard";
    private static PropertyKey AppUserModelId => new() { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
    private sealed record ObservedAppId(string Adapter, string Id);

    public static string Create(RuntimePaths paths, Seat seat, string launcher, string ico, TrayActivationTarget? browserWindow = null)
    {
        RuntimePaths.Inspect(launcher);
        RuntimePaths.Inspect(ico);
        if (!File.Exists(launcher) || !File.Exists(ico)) throw new InputException("The launcher and icon must exist.");
        paths.SeatDirectory(seat.Id, "shortcuts");
        var link = paths.At("seats", seat.Id.ToString("N"), "shortcuts", "Launch.lnk");
        var stateFile = paths.At("seats", seat.Id.ToString("N"), "shortcuts", "window-identity.json");
        string? nativeId = browserWindow is null ? null : ReadWindowAppId(browserWindow);
        if (nativeId is not null) RuntimePaths.WriteJson(stateFile, new ObservedAppId(seat.Adapter, nativeId));
        if (nativeId is null && File.Exists(stateFile))
        {
            var observed = RuntimePaths.ReadJson<ObservedAppId>(stateFile, 4096);
            if (observed.Adapter == seat.Adapter && ValidAppId(observed.Id)) nativeId = observed.Id;
        }
        SaveLink(link, launcher, ["launch", "--seat", seat.Id.ToString("D"), "--root", paths.Root],
            "MORPHFLEX · " + seat.Alias, ico, nativeId ?? $"Morphflex.Seat.S{seat.Id:N}");
        return link;
    }

    public static void SetTrayStartup(RuntimePaths paths, string tray, bool enabled)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (string.IsNullOrWhiteSpace(folder)) throw new InputException("The Windows Startup folder is unavailable.");
        RuntimePaths.Inspect(folder);
        var link = Path.Combine(folder, $"MORPHFLEX Tray {paths.RuntimeScope}.lnk");
        if (!enabled)
        {
            RuntimePaths.Inspect(link);
            File.Delete(link);
            return;
        }
        RuntimePaths.Inspect(tray);
        if (!File.Exists(tray)) throw new InputException("The native Tray Agent is unavailable in this package.");
        SaveLink(link, tray, ["--root", paths.Root], "MORPHFLEX Tray", tray, "Morphflex.Tray");
    }

    private static void SaveLink(string link, string executable, string[] arguments, string description, string icon, string appId)
    {
        string directory = Path.GetDirectoryName(link)!;
        string temporary = Path.Combine(directory, $".morphflex-{Guid.NewGuid():N}.lnk");
        var shellLink = Activator.CreateInstance(Type.GetTypeFromCLSID(new("00021401-0000-0000-C000-000000000046"))!)!;
        try
        {
            var native = (IShellLink)shellLink;
            native.SetPath(executable);
            native.SetWorkingDirectory(Path.GetDirectoryName(executable)!);
            native.SetArguments(NativeJob.CommandLine(arguments));
            native.SetDescription(description);
            native.SetIconLocation(icon, 0);
            var store = (IPropertyStore)shellLink;
            var key = AppUserModelId;
            var value = new Variant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(appId) };
            try { store.SetValue(ref key, ref value); store.Commit(); }
            finally { Marshal.FreeCoTaskMem(value.Pointer); }
            ((IPersistFile)shellLink).Save(temporary, true);
            RuntimePaths.Inspect(link);
            File.Move(temporary, link, true);
            SHChangeNotify(0x00002000, 0x0005, link, IntPtr.Zero);
        }
        finally { Marshal.FinalReleaseComObject(shellLink); File.Delete(temporary); }
    }

    public static string? ReadWindowAppId(TrayActivationTarget target)
    {
        var window = NativeJob.VerifiedWindow(target);
        if (window == IntPtr.Zero) return null;
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(window, ref iid, out var store) < 0 || store is null) return null;
        var value = new Variant();
        try
        {
            var key = AppUserModelId;
            store.GetValue(ref key, out value);
            var id = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
            return ValidAppId(id) ? id : null;
        }
        catch (COMException) { return null; }
        finally
        {
            PropVariantClear(ref value);
            Marshal.FinalReleaseComObject(store);
        }
    }

    private static bool ValidAppId(string? value) =>
        value is { Length: > 0 and <= 128 } && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));

    public static void SetManagerIdentity() => SetCurrentProcessExplicitAppUserModelID(ManagerAppId);

    public static void SetManagerWindowIdentity(IntPtr window, bool enabled)
    {
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out int owner) == 0 || owner != Environment.ProcessId)
            return;
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(window, ref iid, out var store) < 0 || store is null) return;
        var key = AppUserModelId;
        var value = enabled ? new Variant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(ManagerAppId) } : default;
        try { store.SetValue(ref key, ref value); }
        catch (COMException) { }
        finally
        {
            PropVariantClear(ref value);
            Marshal.FinalReleaseComObject(store);
        }
    }

    public static void CreateManagerShortcut(string link, string executable, string icon)
    {
        RuntimePaths.Inspect(link);
        RuntimePaths.Inspect(executable);
        RuntimePaths.Inspect(icon);
        if (!File.Exists(executable) || !File.Exists(icon)) throw new InputException("The Dashboard and its icon must exist.");
        SaveLink(link, executable, [], "MORPHFLEX", icon, ManagerAppId);
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int owner);
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    private static extern void SHChangeNotify(uint eventId, uint flags, string item, IntPtr unused);
    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr window, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);
    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref Variant value);
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    [StructLayout(LayoutKind.Sequential, Pack=4)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    [StructLayout(LayoutKind.Explicit, Size=24)]
    private struct Variant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint i, out PropertyKey key);
        void GetValue(ref PropertyKey key, out Variant value);
        void SetValue(ref PropertyKey key, ref Variant value);
        void Commit();
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath(IntPtr file, int size, IntPtr data, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription(IntPtr name, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory(IntPtr name, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetArguments(IntPtr args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation(IntPtr name, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
