using System.Runtime.InteropServices;

internal static class Program
{
    private const string User32 = "user32.dll";
    private delegate IntPtr WindowProcedure(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    private static readonly WindowProcedure Callback = WindowProc;

    [STAThread]
    private static int Main(string[] args)
    {
        const string name = "MorphflexWin32Probe";
        var module = GetModuleHandle(null);
        var definition = new WindowClass
        {
            Instance = module, ClassName = name, Procedure = Marshal.GetFunctionPointerForDelegate(Callback),
            Background = new IntPtr(6)
        };
        if (RegisterClass(ref definition) == 0) return 1;
        var hwnd = CreateWindowEx(0, name, "MORPHFLEX Win32 feasibility", 0x00CF0000,
            100, 100, 800, 500, IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
        if (hwnd == IntPtr.Zero) return 2;
        CreateWindowEx(0, "STATIC", "MORPHFLEX", 0x50000000, 24, 24, 240, 40, hwnd, IntPtr.Zero, module, IntPtr.Zero);
        ShowWindow(hwnd, 5);
        UpdateWindow(hwnd);
        if (args.Length == 1) File.WriteAllText(args[0], "ready");
        var memory = Marshal.AllocHGlobal(48);
        try
        {
            int result;
            while ((result = GetMessage(memory, IntPtr.Zero, 0, 0)) > 0)
            {
                TranslateMessage(memory);
                DispatchMessage(memory);
            }
            return result < 0 ? 3 : 0;
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    private static IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == 2) { PostQuitMessage(0); return IntPtr.Zero; }
        return DefWindowProc(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public IntPtr Procedure;
        public int ClassExtra, WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string? MenuName, ClassName;
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? module);
    [DllImport(User32, CharSet=CharSet.Unicode)] private static extern ushort RegisterClass(ref WindowClass data);
    [DllImport(User32, CharSet=CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint extra, string type, string name, uint style,
        int left, int top, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);
    [DllImport(User32)] private static extern bool ShowWindow(IntPtr hwnd, int action);
    [DllImport(User32)] private static extern bool UpdateWindow(IntPtr hwnd);
    [DllImport(User32)] private static extern int GetMessage(IntPtr message, IntPtr hwnd, uint min, uint max);
    [DllImport(User32)] private static extern bool TranslateMessage(IntPtr message);
    [DllImport(User32, CharSet=CharSet.Unicode)] private static extern IntPtr DispatchMessage(IntPtr message);
    [DllImport(User32, CharSet=CharSet.Unicode)] private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport(User32)] private static extern void PostQuitMessage(int code);
}
