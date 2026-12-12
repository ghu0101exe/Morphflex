using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class MainWindow
{
    private async Task EditAppearance(SeatCard card)
    {
        if (busy || !ready) return;
        var seat = card.Seat;
        var current = seat.Appearance ?? new SeatAppearance();
        var form = Form("SeatAppearance");
        form.Height = 690;
        var alias = form.Text("Alias", seat.Alias);
        var badge = form.Text("Badge", seat.Badge);
        var tint = form.Text("BadgeColor", seat.BadgeColor);
        var border = form.Text("AppearanceBorder", current.Border);
        var accent = form.Text("AppearanceAccent", current.Accent);
        var show = form.Field("ShowAppearanceBadge", new CheckBox { IsChecked = current.ShowBadge });
        var previewImage = new Image { Width = 41, Height = 41, Margin = new Thickness(12, 5, 11, 5) };
        var previewAlias = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var preview = new DockPanel();
        preview.Children.Add(previewImage);
        preview.Children.Add(previewAlias);
        var shell = new Border { Child = preview, BorderThickness = new Thickness(1, 1, 1, 3), CornerRadius = new CornerRadius(4) };
        shell.SetResourceReference(Border.BackgroundProperty, "Surface");
        shell.SetResourceReference(Border.BorderBrushProperty, "Accent");
        form.Field("TaskbarPreview", shell);
        var iconControls = form.Field("AppearanceIcon", new StackPanel());
        var tools = new WrapPanel();
        iconControls.Children.Add(tools);
        var icon = SeatIcon.Load(Store.Paths, seat);
        bool imported = false;
        var key = current.IconKey;
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        iconControls.Children.Add(error);
        error.SetResourceReference(TextBlock.ForegroundProperty, "Critical");

        var choose = new Button { Content = L("ImportSeatIcon") };
        var reset = new Button { Content = L("ResetAppearance") };
        tools.Children.Add(choose);
        tools.Children.Add(reset);
        choose.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Title = L("ImportSeatIcon"), Filter = "PNG / ICO (*.png;*.ico)|*.png;*.ico", CheckFileExists = true };
            if (picker.ShowDialog(form) != true) return;
            try
            {
                icon = SeatIcon.Import(picker.FileName);
                imported = true;
                error.Visibility = Visibility.Collapsed;
                RefreshPreview();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InputException)
            {
                error.Text = ErrorText(ex);
                error.Visibility = Visibility.Visible;
            }
        };
        reset.Click += (_, _) =>
        {
            icon = null;
            key = null;
            imported = false;
            border.Clear();
            accent.Clear();
            show.IsChecked = false;
            tint.Text = "#F97316";
            error.Visibility = Visibility.Collapsed;
            RefreshPreview();
        };
        foreach (var field in new[] { alias, badge, tint, border, accent })
            field.TextChanged += (_, _) => RefreshPreview();
        show.Checked += (_, _) => RefreshPreview();
        show.Unchecked += (_, _) => RefreshPreview();
        RefreshPreview();

        if (form.ShowDialog() != true) return;
        await Work(async () =>
        {
            var proposed = Proposed();
            Rules.ValidateSeat(proposed);
            if (imported && icon is not null)
                proposed = proposed with { Appearance = proposed.Appearance! with { IconKey = SeatIcon.StoreImport(Store.Paths, seat.Id, icon) } };
            var saved = Store.UpdateAppearance(seat.Id, proposed.Alias, proposed.Badge, proposed.BadgeColor, proposed.Appearance);
            string ico = SeatIcon.Write(Store.Paths, saved);
            var link = Store.Paths.At("seats", saved.Id.ToString("N"), "shortcuts", "Launch.lnk");
            if (File.Exists(link))
                Shortcuts.Create(Store.Paths, saved, Path.Combine(AppContext.BaseDirectory, "Morphflex.Launcher.exe"), ico,
                    await BrowserTarget(card));
            return L("AppearanceSaved");
        });

        Seat Proposed() => seat with
        {
            Alias = alias.Text.Trim(), Badge = badge.Text.Trim(), BadgeColor = tint.Text.Trim(),
            Appearance = new(show.IsChecked == true, Blank(border.Text), Blank(accent.Text), key)
        };

        void RefreshPreview()
        {
            var proposed = Proposed();
            previewAlias.Text = proposed.Alias;
            previewImage.Source = SeatIcon.Preview(proposed, icon, 72);
        }
    }
}
