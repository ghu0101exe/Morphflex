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
        NativeTheme.ApplySystemAppearance();
        SystemParameters.StaticPropertyChanged += NativeTheme.SystemAppearanceChanged;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var view = new MainWindow();
        MainWindow = view;
        view.SourceInitialized += (_, _) => Shortcuts.SetManagerWindowIdentity(new WindowInteropHelper(view).Handle, true);
        view.Closing += (_, args) =>
        {
            if (!args.Cancel) Shortcuts.SetManagerWindowIdentity(new WindowInteropHelper(view).Handle, false);
        };
        view.Show();
        view.Begin(e.Args, started);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= NativeTheme.SystemAppearanceChanged;
        base.OnExit(e);
    }
}
