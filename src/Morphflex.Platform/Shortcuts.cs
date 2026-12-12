using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Morphflex.Core;

namespace Morphflex.Platform;

public static class Shortcuts
{
    public static string Create(RuntimePaths paths, Seat seat, string launcher, string ico)
    {
        RuntimePaths.Inspect(launcher);
        RuntimePaths.Inspect(ico);
        if (!File.Exists(launcher) || !File.Exists(ico)) throw new InputException("The launcher and icon must exist.");
        paths.SeatDirectory(seat.Id, "shortcuts");
        var link = paths.At("seats", seat.Id.ToString("N"), "shortcuts", "Launch.lnk");
        var temporary = paths.At("seats", seat.Id.ToString("N"), "shortcuts", $"{Guid.NewGuid():N}.lnk");
        var shellLink = Activator.CreateInstance(Type.GetTypeFromCLSID(new("00021401-0000-0000-C000-000000000046"))!)!;
        try
        {
            var native = (IShellLink)shellLink;
            native.SetPath(launcher);
            native.SetWorkingDirectory(Path.GetDirectoryName(launcher)!);
            native.SetArguments(NativeJob.CommandLine(["launch", "--seat", seat.Id.ToString("D"), "--root", paths.Root]));
            native.SetDescription("MORPHFLEX · " + seat.Alias);
            native.SetIconLocation(ico, 0);
            var store = (IPropertyStore)shellLink;
            var key = new PropertyKey { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
            var value = new Variant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni($"Morphflex.Seat.S{seat.Id:N}") };
            try { store.SetValue(ref key, ref value); store.Commit(); }
            finally { Marshal.FreeCoTaskMem(value.Pointer); }
            ((IPersistFile)shellLink).Save(temporary, true);
            RuntimePaths.Inspect(link);
            File.Move(temporary, link, true);
            return link;
        }
        finally { Marshal.FinalReleaseComObject(shellLink); File.Delete(temporary); }
    }

    public static void SetManagerIdentity() => SetCurrentProcessExplicitAppUserModelID("Morphflex.Dashboard");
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
