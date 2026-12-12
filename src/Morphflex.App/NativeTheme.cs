using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Morphflex.App;

internal static class NativeTheme
{
    private const int UseImmersiveDarkMode = 20;
    private static readonly (string Token, Func<Brush> Brush)[] SystemPalette =
    [
        ("Base", () => SystemColors.WindowBrush), ("Sidebar", () => SystemColors.WindowBrush),
        ("Surface", () => SystemColors.WindowBrush), ("Control", () => SystemColors.ControlBrush),
        ("Hover", () => SystemColors.ControlBrush), ("Line", () => SystemColors.WindowTextBrush),
        ("Primary", () => SystemColors.WindowTextBrush), ("Secondary", () => SystemColors.WindowTextBrush),
        ("Muted", () => SystemColors.GrayTextBrush), ("Focus", () => SystemColors.WindowTextBrush),
        ("Accent", () => SystemColors.HighlightBrush), ("AccentHover", () => SystemColors.HighlightBrush),
        ("AccentInk", () => SystemColors.HighlightTextBrush), ("AccentText", () => SystemColors.HighlightTextBrush),
        ("SelectedSurface", () => SystemColors.HighlightBrush), ("Healthy", () => SystemColors.WindowTextBrush),
        ("Warning", () => SystemColors.WindowTextBrush), ("Critical", () => SystemColors.WindowTextBrush)
    ];

    public static void Attach(Window window)
    {
        window.SetResourceReference(FrameworkElement.StyleProperty, typeof(Window));
        window.SourceInitialized += (_, _) => Caption(window);
    }

    public static void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Application.Current.Dispatcher.InvokeAsync(ApplySystemAppearance);
    }

    public static void ApplySystemAppearance()
    {
        var resources = Application.Current.Resources;
        foreach (var (token, brush) in SystemPalette)
        {
            if (SystemParameters.HighContrast) resources[token] = brush();
            else resources.Remove(token);
        }
        foreach (Window window in Application.Current.Windows) Caption(window);
    }

    private static void Caption(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        int enabled = SystemParameters.HighContrast ? 0 : 1;
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
