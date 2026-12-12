using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Morphflex.App;

internal sealed class EditorForm : Window
{
    private readonly StackPanel fields = new();
    public Button SaveButton { get; }
    private static string L(string key) => Localization.Get(key);

    public EditorForm(Window owner, string title, string saveLabel = "Save")
    {
        Owner = owner;
        Title = L(title);
        Width = 515;
        Height = 650;
        MaxHeight = SystemParameters.WorkArea.Height * .92;
        MinHeight = 260;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        NativeTheme.Attach(this);
        var layout = new DockPanel { Margin = new Thickness(23, 18, 17, 14) };
        var heading = new TextBlock { Text = Title, Style = (Style)FindResource("PageHeading"), Margin = new Thickness(0, 0, 0, 13) };
        DockPanel.SetDock(heading, Dock.Top);
        layout.Children.Add(heading);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 13, 0, 0) };
        SaveButton = new Button { Content = L(saveLabel), IsDefault = true, Style = (Style)FindResource("PrimaryButton") };
        SaveButton.Click += (_, _) => DialogResult = true;
        actions.Children.Add(SaveButton);
        actions.Children.Add(new Button { Content = L("Cancel"), IsCancel = true });
        DockPanel.SetDock(actions, Dock.Bottom);
        layout.Children.Add(actions);
        layout.Children.Add(new ScrollViewer
        {
            Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 9, 7)
        });
        Content = layout;
    }

    public T Field<T>(string label, T control) where T : FrameworkElement
    {
        System.Windows.Automation.AutomationProperties.SetAutomationId(control, label);
        var caption = new Label { Content = L(label), Target = control, Padding = new Thickness(0, 6, 0, 3) };
        fields.Children.Add(caption);
        control.Margin = new Thickness(0, 0, 0, 3);
        fields.Children.Add(control);
        return control;
    }

    public void SetFieldVisible(FrameworkElement control, bool visible)
    {
        var field = control.Parent is DockPanel row ? row : control;
        int index = fields.Children.IndexOf(field);
        if (index < 1) return;
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        fields.Children[index - 1].Visibility = field.Visibility = visibility;
    }

    public TextBox Text(string label, string? value = null, bool multi = false) => Field(label, new TextBox
    {
        Text = value ?? "",
        AcceptsReturn = multi,
        TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
        VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
        MinHeight = multi ? 125 : 30
    });

    public ComboBox Pick(string label, object options, int selected = 0) => Field(label, new ComboBox
    {
        ItemsSource = (System.Collections.IEnumerable)options, SelectedIndex = selected
    });

    public TextBox Browse(string label, string? value, bool folder)
    {
        var row = new DockPanel { LastChildFill = true };
        var button = new Button { Content = L("Browse"), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        var field = new TextBox { Text = value ?? "", MinHeight = 30 };
        System.Windows.Automation.AutomationProperties.SetName(field, L(label));
        row.Children.Add(field);
        button.Click += (_, _) =>
        {
            if (folder)
            {
                var dialog = new OpenFolderDialog { Title = L(label) };
                if (dialog.ShowDialog(this) == true) field.Text = dialog.FolderName;
            }
            else
            {
                var dialog = new OpenFileDialog { Title = L(label), Filter = "Windows applications (*.exe)|*.exe", CheckFileExists = true };
                if (dialog.ShowDialog(this) == true) field.Text = dialog.FileName;
            }
        };
        Field(label, row);
        return field;
    }
}
