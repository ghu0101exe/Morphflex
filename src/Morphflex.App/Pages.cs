using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class MainWindow
{
    private EditorForm Form(string title) => new(this, title);

    private async Task EditNewAccount()
    {
        if (busy || !ready) return;
        var form = Form("NewAccount");
        form.Height = 420;
        var provider = form.Pick("Provider", Platform.Adapters.Providers.Select(x => new Choice(x.Id, x.Name)).ToArray());
        var name = form.Text("AccountName");
        var email = form.Text("Email");
        var subscription = form.Text("Subscription");
        if (form.ShowDialog() != true) return;
        await Work(() =>
        {
            var display = Rules.Text(name.Text.Trim(), 100);
            var address = Blank(email.Text);
            var plan = Blank(subscription.Text);
            if (address is not null) Rules.Text(address, 128);
            if (plan is not null) Rules.Text(plan, 64);
            Store.CreateAccount(new(Guid.NewGuid(), SelectedKey(provider), display, address, plan,
                null, AccountState.Unverified, null, null));
            return Task.FromResult(L("AccountSaved"));
        });
    }

    private async Task EditSeat(SeatCard? editing)
    {
        if (busy || !ready) return;
        if (editing?.IsActive == true) { ShowStatus(L("CloseBeforeEdit"), true); return; }
        var item = editing?.Seat;
        var form = Form(item is null ? "NewSeat" : "Edit");
        var alias = form.Text("Alias", item?.Alias);
        var name = form.Text("DisplayName", item?.Name);
        var available = Adapters.List().ToArray();
        var target = form.Pick("Adapter", available.Select(x => new Choice(x.Id, x.Name)).ToArray(),
            item is null ? 0 : Array.FindIndex(available, x => x.Id == item.Adapter));
        var accountPicker = form.Pick("AccountLink", Array.Empty<Choice>());
        var accountName = form.Text("AccountName", editing?.Account?.DisplayName ?? "");
        var accountEmail = form.Text("Email", editing?.Account?.Email ?? "");
        var sub = form.Text("Subscription", editing?.Account?.Subscription ?? "");
        var working = form.Browse("WorkingDirectory", item?.WorkingDirectory, folder: true);
        var executable = form.Browse("Executable", item?.Executable, folder: false);
        var url = form.Text("ServiceUrl", item?.Url);
        var badge = form.Text("Badge", item?.Badge);
        var badgeColor = form.Text("BadgeColor", item?.BadgeColor ?? "#FF9A49");
        var tags = form.Text("Tags", item is null ? "" : string.Join(", ", item.Tags));
        var argumentBox = form.Text("Arguments", item is null ? null : string.Join(Environment.NewLine, item.Arguments), multi: true);
        SetAccounts();
        target.SelectionChanged += (_, _) => SetAccounts();
        accountPicker.SelectionChanged += (_, _) => SetAccountFields();

        void SetAccounts()
        {
            var provider = available.FirstOrDefault(x => x.Id == SelectedKey(target))?.Provider;
            var selectedId = item?.AccountId?.ToString("D") ?? (item is null ? "new" : "none");
            var picks = new[] { new Choice("new", L("CreateAccount")), new Choice("none", L("NoAccount")) }
                .Concat(catalog.Accounts.Where(x => x.Provider == provider).Select(x => new Choice(x.Id.ToString("D"), x.DisplayName)))
                .ToArray();
            accountPicker.ItemsSource = picks;
            accountPicker.SelectedItem = picks.FirstOrDefault(x => x.Key == selectedId) ?? picks[0];
            SetAccountFields();
            url.IsEnabled = SelectedKey(target) == "custom-web";
            argumentBox.IsEnabled = SelectedKey(target) is "custom-cli" or "custom-desktop";
        }

        void SetAccountFields()
        {
            var key = SelectedKey(accountPicker);
            var linked = Guid.TryParse(key, out var id) ? catalog.Accounts.FirstOrDefault(x => x.Id == id) : null;
            if (linked is not null)
            {
                accountName.Text = linked.DisplayName;
                accountEmail.Text = linked.Email ?? "";
                sub.Text = linked.Subscription ?? "";
            }
            else
            {
                accountName.Clear();
                accountEmail.Clear();
                sub.Clear();
            }
            bool manual = key == "new";
            accountName.IsEnabled = key != "none" && (manual || linked is not null);
            accountEmail.IsEnabled = manual || linked is { State: AccountState.Unverified };
            sub.IsEnabled = manual || linked is { State: AccountState.Unverified };
        }

        if (form.ShowDialog() != true) return;
        var id = SelectedKey(target);
        if (id is "custom-cli" or "custom-desktop" && !Confirm("Adapter", L("TrustCustom"))) return;
        await Work(() =>
        {
            var info = Adapters.Get(id);
            var now = DateTimeOffset.UtcNow;
            var nameText = name.Text.Trim();
            var aliasText = alias.Text.Trim();
            Account? account = null;
            if (SelectedKey(accountPicker) == "new")
            {
                account = new(Guid.NewGuid(), info.Provider, Blank(accountName.Text) ?? nameText, Blank(accountEmail.Text),
                    Blank(sub.Text), null, AccountState.Unverified, null, null);
            }
            else if (Guid.TryParse(SelectedKey(accountPicker), out Guid linked))
            {
                var original = catalog.Accounts.Single(x => x.Id == linked);
                account = original with
                {
                    DisplayName = accountName.Text.Trim(),
                    Email = original.State == AccountState.Unverified ? Blank(accountEmail.Text) : original.Email,
                    Subscription = original.State == AccountState.Unverified ? Blank(sub.Text) : original.Subscription
                };
            }
            if (account?.Email is { } email) Rules.Text(email, 128);
            if (account?.Subscription is { } plan) Rules.Text(plan, 64);
            var generatedBadge = string.Concat(aliasText.Where(char.IsAsciiLetterOrDigit).Take(4));
            var seat = new Seat(item?.Id ?? Guid.NewGuid(), aliasText, nameText, info.Provider, info.Id, account?.Id,
                Blank(working.Text), Blank(executable.Text), info.Id == "custom-web" ? Blank(url.Text) : null,
                argumentBox.IsEnabled ? argumentBox.Text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries) : [],
                Split(tags.Text), Blank(badge.Text) ?? generatedBadge, badgeColor.Text.Trim(), item?.Created ?? now, now,
                Appearance: item?.Appearance);
            Adapters.Validate(seat);
            Store.SaveSeat(seat, account);
            return Task.FromResult(L("Saved"));
        });
    }

    private static string? Blank(string source) => string.IsNullOrWhiteSpace(source) ? null : source.Trim();
    private static string[] Split(string source) => source.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private UIElement SessionPage()
    {
        var dock = new DockPanel();
        var actions = Toolbar(dock);
        var active = catalog.Sessions.Where(x => x.State is SessionState.Running or SessionState.Stopping or SessionState.Unknown or SessionState.Launching).ToArray();
        var seats = catalog.Seats.ToDictionary(x => x.Id);
        string Alias(Session session) => seats.GetValueOrDefault(session.SeatId)?.Alias ?? session.Adapter;
        var activeIds = active.Select(x => x.Id).ToHashSet();
        SessionDisplay[] rows = [];
        var list = new ListBox { ItemTemplate = (DataTemplate)FindResource("SessionRow") };
        var heading = new TextBlock { Style = (Style)FindResource("SectionHeading"), Margin = new Thickness(0, 1, 0, 8) };
        DockPanel.SetDock(heading, Dock.Top);
        dock.Children.Add(heading);
        var summary = Note("SessionSampleHelp");
        summary.Margin = new Thickness(0, 0, 0, 9);
        DockPanel.SetDock(summary, Dock.Top);
        dock.Children.Add(summary);

        Add(actions, "Hibernate", async () => await StopSessions(active.Select(x => (x, Alias(x))).ToArray(), true),
            "PrimaryButton").IsEnabled = active.Length > 0;
        Add(actions, "Reload", async () => await Work(() => Task.FromResult(L("Reloaded"))));
        Add(actions, "Resources", async () => await Work(async () =>
        {
            var selected = (list.SelectedItem as SessionDisplay)?.Item.Id;
            var samples = await Task.Run(() => active.ToDictionary(x => x.Id, Sessions.Resource), WorkToken);
            using var dashboard = Process.GetCurrentProcess();
            var successful = samples.Values.OfType<ResourceSample>().ToArray();
            summary.Text = $"MORPHFLEX · {MiB(dashboard.WorkingSet64)} MiB  |  {L("ManagedFleet")} · " +
                (active.Length > 0 && successful.Length == 0 ? L("Unavailable") :
                    $"{MiB(successful.Sum(x => x.WorkingSet))} MiB · {successful.Sum(x => x.ProcessCount)} {L("Processes")}") +
                (successful.Length < active.Length || successful.Any(x => !x.Complete) ? $" · {L("Partial")}" : "");
            RenderRows(samples, selected);
            return L("ResourcesUpdated");
        }, reload: false));
        var activate = Add(actions, "ActivateWindow", async () =>
        {
            if (list.SelectedItem is SessionDisplay row) await ActivateSeat(row.Item);
        });
        var close = Add(actions, "CloseSessions", async () =>
        {
            if (list.SelectedItem is SessionDisplay row) await StopSessions([(row.Item, row.Alias)], false);
        });
        activate.IsEnabled = false;
        close.IsEnabled = false;
        list.SelectionChanged += (_, _) =>
        {
            var selected = (list.SelectedItem as SessionDisplay)?.Item;
            activate.IsEnabled = selected?.State == SessionState.Running;
            close.IsEnabled = selected is not null && active.Any(x => x.Id == selected.Id);
        };
        RenderRows(null);
        dock.Children.Add(rows.Length == 0 ? EmptyPane("NoSessionsTitle", "NoSessionsHelp") : list);
        return dock;

        void RenderRows(IReadOnlyDictionary<Guid, ResourceSample?>? samples, Guid? selected = null)
        {
            heading.Text = $"{L("SessionInventory")} · {active.Length} {L("ActiveSessions")}";
            var now = DateTimeOffset.Now;
            rows = catalog.Sessions.OrderByDescending(x => activeIds.Contains(x.Id)).ThenByDescending(x => x.Started).Select(item =>
            {
                var provider = Platform.Adapters.Providers.FirstOrDefault(x => x.Id == seats.GetValueOrDefault(item.SeatId)?.Provider)?.Name ?? item.Adapter;
                var end = item.Ended ?? now;
                var duration = end > item.Started ? end - item.Started : TimeSpan.Zero;
                var sample = samples?.GetValueOrDefault(item.Id);
                var living = activeIds.Contains(item.Id);
                var ownership = sample is { ProcessCount: > 0 } ? L("JobVerified") :
                    living && (item.State == SessionState.Unknown || samples is not null) ? L("ownership-unavailable") : living ? L("NotMeasured") : L("Stopped");
                var resources = sample is null ? L(living && samples is null ? "NotMeasured" : "Unavailable") :
                    $"{MiB(sample.WorkingSet)} MiB · {sample.ProcessCount} PID" + (sample.Complete ? "" : $" · {L("Partial")}");
                var resourceDetail = sample is null ? resources :
                    $"{resources} · {MiB(sample.PrivateBytes)} MiB {L("PrivateMemory")} · {sample.Cpu.TotalSeconds:0.0}s CPU";
                var elapsed = duration.ToString(duration.Days > 0 ? @"d\.hh\:mm\:ss" : @"hh\:mm\:ss");
                return new SessionDisplay(item, Alias(item), provider, L(item.State.ToString()), item.ProjectPath,
                    elapsed, ownership, resources, resourceDetail);
            }).ToArray();
            list.ItemsSource = rows;
            list.SelectedItem = rows.FirstOrDefault(x => x.Item.Id == selected);
        }
    }

    private sealed record SessionDisplay(Session Item, string Alias, string Provider, string State, string Project,
        string Duration, string Ownership, string Resources, string ResourceDetail);

    private UIElement SecurityPage()
    {
        var root = new StackPanel { MaxWidth = 800, HorizontalAlignment = HorizontalAlignment.Left };
        var storage = Section(root, "RuntimeStorage");
        storage.Children.Add(ValueText(Store.Paths.Root));
        storage.Children.Add(Note("RuntimeSecurity"));
        Add(storage, "OpenRuntime", () => FolderTask(Store.Paths.Root)).HorizontalAlignment = HorizontalAlignment.Left;
        var policy = Section(root, "SecurityBoundaries");
        policy.Children.Add(Note("SecurityText"));
        var seatStatus = Section(root, "SeatProfileStatus");
        foreach (var seat in catalog.Seats.Where(x => !x.Archived))
        {
            var capabilities = adapterMap.GetValueOrDefault(seat.Adapter)?.Capabilities ?? Capability.None;
            string support = capabilities.HasFlag(Capability.SeparateProfile) ? "ProfileSupported" : "ProfileUnavailable";
            var auth = seat.Authentication?.State.ToString() ?? "Unverified";
            seatStatus.Children.Add(ValueText($"{seat.Alias}  ·  {L(support)}  ·  {L(auth)}"));
        }
        if (!catalog.Seats.Any(x => !x.Archived)) seatStatus.Children.Add(Note("NoSeatsHelp"));
        return Scrollable(root);
    }

    private async Task DnsDiagnostic()
    {
        var form = Form("Diagnostics");
        form.Height = 290;
        var url = form.Text("ServiceUrl", "https://chatgpt.com/");
        if (form.ShowDialog() != true || !Confirm("Diagnostics", L("DnsConfirm"))) return;
        await Work(async () =>
        {
            var host = Rules.Https(url.Text).DnsSafeHost;
            using var time = CancellationTokenSource.CreateLinkedTokenSource(WorkToken);
            time.CancelAfter(TimeSpan.FromSeconds(8));
            Store.Audit("dns-diagnostic-requested");
            var addresses = await Dns.GetHostAddressesAsync(host, time.Token);
            return $"{host} · {addresses.Length} {L("DnsAddresses")}";
        }, reload: false);
    }

    private UIElement SettingsPage()
    {
        var dock = new DockPanel();
        var actions = Toolbar(dock);
        var root = new StackPanel { MaxWidth = 800, HorizontalAlignment = HorizontalAlignment.Left };
        var general = Section(root, "General");
        general.Children.Add(Note("GeneralSettingsHelp"));
        var operating = new StackPanel();
        root.Children.Add(operating);

        var language = Section(root, "Language");
        var lang = new ComboBox
        {
            ItemsSource = new[] { new Choice("en", "English"), new Choice("vi", "Tiếng Việt") },
            SelectedIndex = settings.Language == "vi" ? 1 : 0, Width = 165, HorizontalAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetAutomationId(lang, "LanguageChoice");
        AutomationProperties.SetName(lang, L("Language"));
        language.Children.Add(lang);

        var storage = Section(root, "RuntimeStorage");
        storage.Children.Add(ValueText(Store.Paths.Root));
        storage.Children.Add(Note("RuntimeHelp"));
        var storageActions = Row(storage);
        Add(storageActions, "OpenRuntime", () => FolderTask(Store.Paths.Root));
        Add(storageActions, "ChangeRuntime", ChooseRuntimeAsync);
        Add(storageActions, "Backup", async () =>
        {
            var dialog = new SaveFileDialog { AddExtension = true, Filter = "JSON (*.json)|*.json", FileName = "morphflex-backup.json" };
            if (dialog.ShowDialog(this) == true) await Work(() =>
            {
                MetadataBackup.ExportMetadata(dialog.FileName);
                return Task.FromResult(L("Saved"));
            }, reload: false);
        });
        Add(storageActions, "Restore", async () =>
        {
            var file = PickFile("JSON (*.json)|*.json");
            if (file is null || !Confirm("Restore", L("RestoreConfirm"))) return;
            await Work(async () =>
            {
                var count = await Task.Run(() => MetadataBackup.ImportMetadata(file, Adapters), WorkToken);
                settings = Store.LoadSettings();
                Localization.Set(settings.Language);
                ConfigureNavigation();
                return $"{L("Restored")} {count}";
            });
        });

        var appearance = Section(root, "Appearance");
        var compact = new CheckBox { Content = L("Compact"), IsChecked = settings.Compact, Margin = new Thickness(0, 5, 0, 9) };
        var used = new CheckBox { Content = L("DisplayUsed"), IsChecked = settings.ShowUsed, Margin = new Thickness(0, 0, 0, 7) };
        appearance.Children.Add(compact);
        appearance.Children.Add(used);

        var tray = Section(operating, "WindowsTray");
        var fleet = new TrayFleetService(Store, Adapters);
        var preferences = fleet.LoadPreferences();
        var mode = new ComboBox
        {
            ItemsSource = Enum.GetValues<OperatingMode>().Select(x => new Choice(x.ToString(), L(x.ToString()))).ToArray(),
            SelectedIndex = (int)preferences.Mode!.Value, HorizontalAlignment = HorizontalAlignment.Left,
            Width = 245, Margin = new Thickness(0, 5, 0, 7)
        };
        AutomationProperties.SetName(mode, L("OperatingMode"));
        AutomationProperties.SetAutomationId(mode, "OperatingModeChoice");
        tray.Children.Add(Note("OperatingMode"));
        tray.Children.Add(mode);
        var modeHelp = Note("LauncherOnlyHelp");
        tray.Children.Add(modeHelp);
        var closeBehavior = new ComboBox
        {
            ItemsSource = new[] { new Choice("close", L("CloseDashboard")), new Choice("tray", L("KeepTray")), new Choice("ask", L("AskClose")) },
            SelectedIndex = (int)preferences.CloseBehavior, HorizontalAlignment = HorizontalAlignment.Left,
            Width = 245, Margin = new Thickness(0, 5, 0, 9)
        };
        AutomationProperties.SetName(closeBehavior, L("DashboardCloseBehavior"));
        tray.Children.Add(Note("DashboardCloseBehavior"));
        tray.Children.Add(closeBehavior);
        var privacy = new CheckBox { Content = L("TrayPrivacy"), IsChecked = preferences.PrivacyMode, Margin = new Thickness(0, 2, 0, 7) };
        var startup = new CheckBox { Content = L("TraySignInStartup"), IsChecked = preferences.StartAtSignIn, Margin = new Thickness(0, 2, 0, 7) };
        tray.Children.Add(privacy);
        tray.Children.Add(startup);
        var trayActions = Row(tray);
        var startTray = Add(trayActions, "StartTray", async () => await Work(async () =>
        {
            await SaveTrayPreferences();
            return await TrayIntegration.StartAndConfirmAsync(Store.Paths, WorkToken) ? L("TrayReady") :
                throw new InputException(L("TrayStartFailed"));
        }, reload: false));
        var stopTray = Add(trayActions, "StopTray", async () => await Work(async () =>
            await TrayIntegration.StopAndConfirmAsync(Store.Paths, WorkToken) ? L("TrayStopped") :
                throw new InputException(L("TrayStopFailed")), reload: false));
        stopTray.IsEnabled = TrayIntegration.Available;
        mode.SelectionChanged += (_, _) => UpdateTrayControls();
        UpdateTrayControls();
        if (!TrayIntegration.Available) tray.Children.Add(Note("TrayUnavailable"));

        OperatingMode SelectedMode() => Enum.Parse<OperatingMode>(SelectedKey(mode));

        void UpdateTrayControls()
        {
            var selected = SelectedMode();
            modeHelp.Text = L(selected + "Help");
            bool trayEnabled = selected == OperatingMode.LightweightTray && TrayIntegration.Available;
            startTray.IsEnabled = startup.IsEnabled = closeBehavior.IsEnabled = privacy.IsEnabled = trayEnabled;
        }

        async Task SaveTrayPreferences()
        {
            var selected = SelectedMode();
            var next = new TrayPreferences(privacy.IsChecked == true, (TrayCloseBehavior)closeBehavior.SelectedIndex,
                selected == OperatingMode.LightweightTray && startup.IsChecked == true, selected);
            if (next != preferences)
            {
                if (next.StartAtSignIn != preferences.StartAtSignIn)
                    Shortcuts.SetTrayStartup(Store.Paths, TrayIntegration.Executable, next.StartAtSignIn);
                try { fleet.UpdatePreferences(new(next.PrivacyMode, next.CloseBehavior, next.StartAtSignIn, next.Mode)); }
                catch
                {
                    if (next.StartAtSignIn != preferences.StartAtSignIn)
                        Shortcuts.SetTrayStartup(Store.Paths, TrayIntegration.Executable, preferences.StartAtSignIn);
                    throw;
                }
                preferences = next;
            }
            if (selected != OperatingMode.LightweightTray)
            {
                startup.IsChecked = false;
                if (!await TrayIntegration.StopAndConfirmAsync(Store.Paths, WorkToken))
                    throw new InputException(L("TrayStopFailed"));
            }
        }

        var integration = Section(root, "ApplicationIntegration");
        integration.Children.Add(Note("IntegrationHelp"));
        var manifests = Adapters.Extensions();
        foreach (var item in manifests) integration.Children.Add(ValueText($"{item.Name} · {item.Id} · {item.Website}"));
        Add(Row(integration), "ImportManifest", async () =>
        {
            var file = PickFile("JSON (*.json)|*.json");
            if (file is null) return;
            await Work(() =>
            {
                var item = Adapters.ImportExtension(file);
                return Task.FromResult(item.Name + " · " + L("Saved"));
            });
        });

        var diagnostics = Section(root, "DiagnosticsGroup");
        diagnostics.Children.Add(Note("DiagnosticsHelp"));
        Add(Row(diagnostics), "Diagnostics", DnsDiagnostic);
        var about = Section(root, "About");
        var version = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];
        about.Children.Add(ValueText($"MORPHFLEX {version}"));
        about.Children.Add(Note("AboutDescription"));

        Add(actions, "Save", async () => await Work(async () =>
        {
            await SaveTrayPreferences();
            settings = new(SelectedKey(lang), compact.IsChecked == true, used.IsChecked == true);
            Store.SaveSettings(settings);
            Localization.Set(settings.Language);
            ConfigureNavigation();
            PopulateFilters();
            RenderPage();
            return L("Saved");
        }, reload: false), "PrimaryButton");
        dock.Children.Add(Scrollable(root));
        return dock;
    }

    private async void ChangeRuntime_Click(object sender, RoutedEventArgs e) => await ChooseRuntimeAsync();

    private async Task ChooseRuntimeAsync()
    {
        if (busy) return;
        var form = Form("ChangeRuntime");
        form.Height = 300;
        var field = form.Browse("RuntimeFolder", store?.Paths.Root, folder: true);
        if (form.ShowDialog() != true) return;
        try
        {
            var requested = field.Text.Trim();
            if (requested.Length == 0) throw new InputException(L("RuntimeFolderRequired"));
            var folder = await Task.Run(() => new RuntimePaths(requested).Root, lifetime.Token);
            DashboardRuntime.Save(folder);
            if (!StringComparer.OrdinalIgnoreCase.Equals(store?.Paths.Root, folder))
            {
                var executable = Environment.ProcessPath ?? throw new InputException(L("OperationError"));
                var start = new ProcessStartInfo(executable) { UseShellExecute = false };
                start.ArgumentList.Add("--root");
                start.ArgumentList.Add(folder);
                using var next = Process.Start(start) ?? throw new InputException(L("OperationError"));
                mayClose = true;
                Close();
                return;
            }
            ShowStatus(L("Saved"));
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private static TextBlock ValueText(string value) => new()
    {
        Text = value, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5)
    };

    private Grid EmptyPane(string heading, string body)
    {
        var pane = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 14, 16, 0) };
        text.Children.Add(new TextBlock { Text = L(heading), Style = (Style)FindResource("SectionHeading") });
        text.Children.Add(Note(body));
        var border = new Border { Style = (Style)FindResource("Card"), Child = text, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(0, 0, 0, 15) };
        pane.Children.Add(border);
        return pane;
    }

    private StackPanel Section(Panel parent, string title)
    {
        var contents = new StackPanel();
        contents.Children.Add(new TextBlock
        {
            Text = L(title), Style = (Style)FindResource("SectionHeading"), Margin = new Thickness(0, 0, 0, 7)
        });
        var divider = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 11, 0, 15), Child = contents };
        divider.SetResourceReference(Border.BorderBrushProperty, "Line");
        parent.Children.Add(divider);
        return contents;
    }

    private static WrapPanel Row(Panel parent)
    {
        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        parent.Children.Add(actions);
        return actions;
    }

    private static ScrollViewer Scrollable(UIElement element) => new() { Content = element, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private static TextBlock Note(string key)
    {
        var text = new TextBlock { Text = L(key), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 14, 0) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "Secondary");
        return text;
    }

    private static WrapPanel Toolbar(DockPanel dock)
    {
        var tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(tools, Dock.Top);
        dock.Children.Add(tools);
        return tools;
    }

    private Button Add(Panel panel, string label, Func<Task> action, string? style = null)
    {
        var button = new Button { Content = L(label) };
        if (style is not null) button.Style = (Style)FindResource(style);
        button.Click += async (_, _) =>
        {
            if (busy) return;
            try { await action(); }
            catch (Exception ex) { ShowError(ex); }
        };
        panel.Children.Add(button);
        return button;
    }

    private Task FolderTask(string path) { OpenFolder(path); return Task.CompletedTask; }
    private string? PickFile(string filter)
    {
        var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }
}
