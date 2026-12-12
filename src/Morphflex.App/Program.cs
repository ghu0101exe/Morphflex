using Morphflex.Platform;

namespace Morphflex.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Shortcuts.SetManagerIdentity();
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
