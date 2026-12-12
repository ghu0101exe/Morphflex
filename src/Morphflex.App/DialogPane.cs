using System.Windows;
using System.Windows.Controls;

namespace Morphflex.App;

internal static class DialogPane
{
    public static int Choose(Window owner, string title, string message, string[] labels)
    {
        var dialog = new Window
        {
            Owner = owner, Title = title, Width = 520, SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Min(owner.ActualHeight, 530), ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        NativeTheme.Attach(dialog);
        var body = new DockPanel { Margin = new Thickness(22, 17, 20, 13) };
        var heading = new TextBlock
        {
            Text = title, Style = (Style)owner.FindResource("SectionHeading"), Margin = new Thickness(0, 0, 0, 10)
        };
        DockPanel.SetDock(heading, Dock.Top);
        body.Children.Add(heading);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        int result = 0;
        for (int i = 0; i < labels.Length; i++)
        {
            int selected = i;
            var button = new Button { Content = labels[i], IsDefault = i == 0, IsCancel = i == 0 };
            button.Click += (_, _) => { result = selected; dialog.DialogResult = selected != 0; };
            actions.Children.Add(button);
        }
        body.Children.Add(new ScrollViewer
        {
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        dialog.Content = body;
        dialog.ShowDialog();
        return result;
    }
}
