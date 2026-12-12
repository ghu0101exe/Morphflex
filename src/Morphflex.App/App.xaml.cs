using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var started = Stopwatch.GetTimestamp();
        base.OnStartup(e);
        Shortcuts.SetManagerIdentity();
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var view = new MainWindow();
        MainWindow = view;
        view.Show();
        view.Begin(e.Args, started);
    }
}
