using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class MainWindow
{
    private async Task AddAiAccount()
    {
        if (busy || !ready) return;
        var form = new EditorForm(this, "AddAiAccount", "CreateAiAccount");
        var definitions = Adapters.List();
        var provider = form.Pick("Provider", Platform.Adapters.Providers.Select(x => new Choice(x.Id, x.Name)).ToArray());
        var application = form.Pick("ApplicationType", Array.Empty<Choice>());
        var help = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 5) };
        AutomationProperties.SetLiveSetting(help, AutomationLiveSetting.Polite);
        form.Field("SetupDetails", help);
        var displayName = form.Text("DisplayName");
        var accent = form.Pick("Appearance", new[]
        {
            new Choice("#F97316", L("ProviderDefault")), new Choice("#60A5FA", L("AccentBlue")),
            new Choice("#34D399", L("AccentGreen")), new Choice("#C084FC", L("AccentPurple"))
        });
        var workFolder = form.Browse("OptionalWorkingDirectory", null, folder: true);
        var executable = form.Browse("OptionalExecutable", null, folder: false);
        var site = form.Text("ServiceUrl");
        var launch = form.Field("AfterSetup", new CheckBox { Content = L("LaunchAfterSetup"), IsChecked = true });

        provider.SelectionChanged += (_, _) => SetApplications();
        application.SelectionChanged += (_, _) => UpdateSelection();
        displayName.TextChanged += (_, _) => UpdateSelection();
        executable.TextChanged += (_, _) => UpdateSelection();
        site.TextChanged += (_, _) => UpdateSelection();
        SetApplications();
        if (form.ShowDialog() != true) return;

        var selected = definitions.Single(x => x.Id == SelectedKey(application));
        if (selected.Id is "custom-cli" or "custom-desktop" && !Confirm("Adapter", L("TrustCustom"))) return;
        var id = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var name = displayName.Text.Trim();
        var alias = string.Concat(name.Where(char.IsAsciiLetterOrDigit).Take(24));
        if (alias.Length == 0 || catalog.Seats.Any(x => StringComparer.OrdinalIgnoreCase.Equals(x.Alias, alias)))
            alias = $"{(alias.Length == 0 ? "seat" : alias[..Math.Min(alias.Length, 15)])}-{id.ToString("N")[..8]}";
        var tint = SelectedKey(accent);
        var now = DateTimeOffset.UtcNow;
        var seat = new Seat(id, alias, name, selected.Provider, selected.Id, accountId,
            selected.Capabilities.HasFlag(Capability.Web) ? null : Blank(workFolder.Text), Blank(executable.Text),
            selected.Id == "custom-web" ? Blank(site.Text) : null,
            [], [], alias[..Math.Min(alias.Length, 4)], tint, now, now,
            Appearance: accent.SelectedIndex > 0 ? new(Border: tint) : null);
        var shouldLaunch = launch.IsChecked == true;

        await Work(async () =>
        {
            Adapters.Validate(seat);
            var launcher = Path.Combine(AppContext.BaseDirectory, "Morphflex.Launcher.exe");
            await Task.Run(() => Store.SaveSeat(seat, new(accountId, selected.Provider, name, null, null,
                null, AccountState.Unverified, null, null)), WorkToken);
            try
            {
                if (File.Exists(launcher) && selected.Capabilities.HasFlag(Capability.Shortcut))
                    Shortcuts.Create(Store.Paths, seat, launcher, SeatIcon.Write(Store.Paths, seat));
                if (shouldLaunch) await Task.Run(() => Sessions.Launch(seat.Id, WorkToken), WorkToken);
            }
            catch (Exception ex) when (ex is InputException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
            {
                await Reload();
                throw new InputException($"{L("AiAccountSaved")} {ErrorText(ex)}");
            }
            return shouldLaunch ? L("AiAccountLaunched") : L("AiAccountSaved");
        });

        void SetApplications()
        {
            application.ItemsSource = definitions.Where(x => x.Provider == SelectedKey(provider)).Select(x => new Choice(x.Id, x.Name)).ToArray();
            application.SelectedIndex = 0;
            UpdateSelection();
        }

        void UpdateSelection()
        {
            var adapter = definitions.FirstOrDefault(x => x.Id == SelectedKey(application));
            bool supported = adapter is { Capabilities: not Capability.None };
            bool web = adapter?.Capabilities.HasFlag(Capability.Web) == true;
            bool needsSite = adapter?.Id == "custom-web";
            foreach (var field in new FrameworkElement[] { displayName, accent, executable, launch }) form.SetFieldVisible(field, supported);
            form.SetFieldVisible(workFolder, supported && !web);
            form.SetFieldVisible(site, needsSite);
            form.Height = supported ? 650 : 380;
            bool needsExecutable = adapter?.Id is "custom-cli" or "custom-desktop";
            form.SaveButton.IsEnabled = supported && !string.IsNullOrWhiteSpace(displayName.Text) &&
                (!needsSite || !string.IsNullOrWhiteSpace(site.Text)) &&
                (!needsExecutable || !string.IsNullOrWhiteSpace(executable.Text));
            help.Text = L(adapter?.Id switch
            {
                "codex-desktop" => "CodexDesktopUnavailable",
                "antigravity" => "AntigravityUnavailable",
                "codex-cli" => "OnboardingCodexSignIn",
                _ when supported => "OnboardingProviderSignIn",
                _ => "Unavailable"
            });
        }
    }
}
