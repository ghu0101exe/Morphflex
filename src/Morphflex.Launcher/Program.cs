using System.Runtime.InteropServices;
using Morphflex.Core;
using Morphflex.Platform;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length is not (3 or 5) || args[0] != "launch" || args[1] != "--seat" ||
                !Guid.TryParse(args[2], out var seat) || args.Length == 5 && args[3] != "--root")
                throw new InputException("Usage: Morphflex.Launcher.exe launch --seat <UUID> [--root <path>]");
            var paths = new RuntimePaths(args.Length == 5 ? args[4] : null);
            var store = new RegistryStore(paths);
            var session = new SessionService(store, new Adapters(paths)).Launch(seat);
            return session.State == SessionState.Running ? 0 : 2;
        }
        catch (Exception e)
        {
            MessageBox(IntPtr.Zero, e is InputException ? e.Message : "The local seat could not be launched.",
                "MORPHFLEX", 0x10);
            return 1;
        }
    }

    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    private static extern int MessageBox(IntPtr hwnd, string message, string title, uint type);
}
