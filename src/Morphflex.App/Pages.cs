using System.Diagnostics;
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
                Split(tags.Text), Blank(badge.Text) ?? generatedBadge, badgeColor.Text.Trim(), item?.Created ?? now, now);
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
        var names = catalog.Seats.ToDictionary(x => x.Id, x => x.Alias);
        var list = new ListBox();
        var rows = catalog.Sessions.Select(item => new Choice(item.Id.ToString(), SessionLine(item, names.GetValueOrDefault(item.SeatId, "")))).ToArray();
        list.ItemsSource = rows;
        Add(actions, "Reload", async () => await Work(() => Task.FromResult(L("Reloaded"))));
        Add(actions, "Resources", async () => await Work(async () =>
        {
            var summary = await Task.Run(() => active.Select(x => (Session: x, Sample: Sessions.Resource(x))).ToArray(), WorkToken);
            var total = summary.Where(x => x.Sample is not null).Select(x => x.Sample!).ToArray();
            using var dashboard = Process.GetCurrentProcess();
            var manager = $"MORPHFLEX · {MiB(dashboard.WorkingSet64)} MiB WS · {MiB(dashboard.PrivateMemorySize64)} MiB private";
            var fleet = active.Length > 0 && total.Length == 0 ? L("Unavailable") :
                $"{total.Sum(x => x.ProcessCount)} {L("Processes")} · {MiB(total.Sum(x => x.WorkingSet))} MiB WS · {MiB(total.Sum(x => x.PrivateBytes))} MiB private";
            var title = manager + "\n" + L("ManagedFleet") + " · " + fleet +
                (total.Length < active.Length || total.Any(x => !x.Complete) ? " · " + L("Partial") : "");
            MessageBox.Show(this, title + "\n\n" + string.Join("\n", summary.Select(x =>
            {
                var p = x.Sample;
                return p is null ? $"{names.GetValueOrDefault(x.Session.SeatId)} · {L("Unavailable")}" :
                    $"{names.GetValueOrDefault(x.Session.SeatId)} · {p.ProcessCount} PID · {MiB(p.WorkingSet)} MiB WS · " +
                    $"{MiB(p.PrivateBytes)} MiB private · {p.Cpu.TotalSeconds:0.0}s CPU" + (p.Complete ? "" : $" · {L("Partial")}");
            })), L("Resources"), MessageBoxButton.OK, MessageBoxImage.Information);
            return title;
        }, reload: false));
        var close = Add(actions, "CloseSessions", async () =>
        {
            if (list.SelectedItem is not Choice selected) return;
            var item = active.FirstOrDefault(x => x.Id.ToString() == selected.Key);
            if (item is not null) await StopSessions([(item, names.GetValueOrDefault(item.SeatId, item.Adapter))], false);
        });
        close.IsEnabled = false;
        list.SelectionChanged += (_, _) => close.IsEnabled = list.SelectedItem is Choice x && active.Any(s => s.Id.ToString() == x.Key);
        Add(actions, "Hibernate", async () => await StopSessions(active.Select(x =>
            (x, names.GetValueOrDefault(x.SeatId, x.Adapter))).ToArray(), true)).IsEnabled = active.Length > 0;
        dock.Children.Add(rows.Length == 0 ? Note("NoSession") : list);
        return dock;
    }

    private static string SessionLine(Session session, string alias) =>
        $"{alias}   ·   {L(session.State.ToString())}   ·   {session.Started.LocalDateTime:g}" +
        (session.Ended is { } end ? $"  →  {end.LocalDateTime:g}" : "") + $"   ·   {session.ProjectPath}";

    private UIElement SecurityPage()
    {
        var dock = new DockPanel();
        var tools = Toolbar(dock);
        Add(tools, "OpenRuntime", () => FolderTask(Store.Paths.Root));
        Add(tools, "Diagnostics", async () =>
        {
            var form = Form("Diagnostics");
            form.Height = 240;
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
        });
        var text = L("SecurityText") + "\n\n" + Store.Paths.Root + "\n\n" + string.Join("\n", catalog.Seats.Select(seat =>
        {
            var flags = adapterMap.GetValueOrDefault(seat.Adapter)?.Capabilities;
            return $"{seat.Alias} · {L(flags?.HasFlag(Capability.SeparateProfile) == true ? "ProfileConfigured" : "ProfileUnavailable")}";
        }));
        dock.Children.Add(Scrollable(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }));
        return dock;
    }

    private UIElement SettingsPage()
    {
        var dock = new DockPanel();
        var root = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        var lang = new ComboBox { ItemsSource = new[] { new Choice("en", "English"), new Choice("vi", "Tiếng Việt") },
            SelectedIndex = settings.Language == "vi" ? 1 : 0, Width = 165, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) };
        AutomationProperties.SetAutomationId(lang, "LanguageChoice");
        var compact = new CheckBox { Content = L("Compact"), IsChecked = settings.Compact, Margin = new Thickness(0, 0, 0, 8) };
        var used = new CheckBox { Content = L("DisplayUsed"), IsChecked = settings.ShowUsed, Margin = new Thickness(0, 0, 0, 12) };
        root.Children.Add(new TextBlock { Text = L("Language") });
        root.Children.Add(lang);
        root.Children.Add(compact);
        root.Children.Add(used);
        var buttons = new WrapPanel();
        Add(buttons, "Save", async () => await Work(() =>
        {
            settings = new(SelectedKey(lang), compact.IsChecked == true, used.IsChecked == true);
            Store.SaveSettings(settings);
            Localization.Set(settings.Language);
            ConfigureNavigation();
            PopulateFilters();
            RenderPage();
            return Task.FromResult(L("Saved"));
        }, reload: false));
        Add(buttons, "Backup", async () =>
        {
            var dialog = new SaveFileDialog { AddExtension = true, Filter = "JSON (*.json)|*.json", FileName = "morphflex-backup.json" };
            if (dialog.ShowDialog(this) == true) await Work(() =>
            {
                Assets.ExportMetadata(dialog.FileName);
                return Task.FromResult(L("Saved"));
            }, reload: false);
        });
        Add(buttons, "Restore", async () =>
        {
            var file = PickFile("JSON (*.json)|*.json");
            if (file is null || !Confirm("Restore", L("RestoreConfirm"))) return;
            await Work(async () =>
            {
                var count = await Task.Run(() => Assets.ImportMetadata(file, Adapters), WorkToken);
                settings = Store.LoadSettings();
                Localization.Set(settings.Language);
                ConfigureNavigation();
                return $"{L("Restored")} {count}";
            });
        });
        Add(buttons, "OpenRuntime", () => FolderTask(Store.Paths.Root));
        Add(buttons, "ChangeRuntime", ChooseRuntimeAsync);
        root.Children.Add(buttons);
        root.Children.Add(new TextBlock { Text = Store.Paths.Root + "\n" + L("RuntimeHelp"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        dock.Children.Add(root);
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
                Close();
                return;
            }
            ShowStatus(L("Saved"));
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private UIElement PluginsPage()
    {
        var dock = new DockPanel();
        var actions = Toolbar(dock);
        Add(actions, "ImportManifest", async () =>
        {
            var file = PickFile("JSON (*.json)|*.json");
            if (file is null) return;
            await Work(() =>
            {
                var item = Adapters.ImportExtension(file);
                return Task.FromResult(item.Name + " · " + L("Saved"));
            });
        });
        var items = Adapters.Extensions();
        dock.Children.Add(items.Count == 0 ? Note("NoPlugins") : new ListBox
        {
            ItemsSource = items.Select(x => $"{x.Name}  ·  {x.Id}  ·  {x.Website}").ToArray()
        });
        return dock;
    }

    private UIElement AssetPage(AssetKind[] kinds)
    {
        var dock = new DockPanel();
        var toolbar = new StackPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        dock.Children.Add(toolbar);
        var actions = new WrapPanel();
        toolbar.Children.Add(actions);
        var search = new TextBox { Margin = new Thickness(0, 0, 5, 8), Width = 260, HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = L("AssetSearch") };
        toolbar.Children.Add(search);
        var list = new ListBox();
        dock.Children.Add(list);
        var all = Store.Assets().Where(x => kinds.Contains(x.Kind)).ToArray();
        var map = all.ToDictionary(x => x.Id);
        SetAssetList();
        search.TextChanged += (_, _) => SetAssetList();
        list.SelectionChanged += (_, _) => ToggleActions();
        void SetAssetList()
        {
            list.ItemsSource = all.Where(x => search.Text.Length == 0 || x.Name.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) ||
                x.Tags.Any(tag => tag.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)))
                .Select(x => new Choice(x.Id.ToString(), $"{x.Name}  ·  {L(x.Kind.ToString())}  ·  v{x.Version}  ·  {string.Join(", ", x.Tags)}")).ToArray();
        }
        SharedAsset? Picked() => list.SelectedItem is Choice x ? map.GetValueOrDefault(Guid.Parse(x.Key)) : null;
        void ToggleActions()
        {
            foreach (var button in actions.Children.OfType<Button>().Where(x => Equals(x.Tag, "needs-asset")))
                button.IsEnabled = Picked() is not null;
        }
        void Needs(string label, Func<SharedAsset, Task> action)
        {
            var button = Add(actions, label, async () =>
            {
                if (Picked() is { } picked) await action(picked);
            });
            button.Tag = "needs-asset";
            button.IsEnabled = false;
        }
        Add(actions, "NewAsset", () => EditAsset(null, kinds, null));
        Add(actions, "ImportAsset", async () =>
        {
            var file = PickFile("Text, Markdown and JSON (*.txt;*.md;*.json)|*.txt;*.md;*.json");
            if (file is null) return;
            try { await EditAsset(null, kinds, Assets.ImportText(file)); }
            catch (Exception ex) { ShowError(ex); }
        });
        Needs("Edit", item => EditAsset(item, kinds, null));
        Needs("Export", async item =>
        {
            var file = new SaveFileDialog { FileName = item.Kind == AssetKind.Mcp ? "asset.json" : "asset.md" };
            if (file.ShowDialog(this) == true) await Work(() =>
            {
                Assets.Export(item, file.FileName);
                return Task.FromResult(L("Saved"));
            }, reload: false);
        });
        Needs("Deploy", item => Deployment(item, rollback: false));
        Needs("Rollback", item => Deployment(item, rollback: true));
        return dock;
    }

    private async Task EditAsset(SharedAsset? existing, AssetKind[] kinds, string? imported)
    {
        var form = Form(existing is null ? "NewAsset" : "Edit");
        var kind = form.Pick("AssetKind", kinds.Select(x => new Choice(x.ToString(), L(x.ToString()))).ToArray(),
            existing is null ? 0 : Array.IndexOf(kinds, existing.Kind));
        var name = form.Text("DisplayName", existing?.Name);
        var tag = form.Text("Tags", existing is null ? null : string.Join(", ", existing.Tags));
        var adapter = form.Text("Compatibility", existing is null ? null : string.Join(", ", existing.Adapters));
        var content = form.Text("Content", imported ?? existing?.Body, multi: true);
        if (existing is not null)
        {
            kind.IsEnabled = false;
            var history = Store.AssetVersions(existing.Id);
            var version = form.Pick("Versions", history.Select(x => "v" + x.Version + " · " + x.Updated.LocalDateTime.ToString("g")).ToArray());
            version.SelectionChanged += (_, _) =>
            {
                if (version.SelectedIndex < 0) return;
                var selected = history[version.SelectedIndex];
                name.Text = selected.Name;
                tag.Text = string.Join(", ", selected.Tags);
                adapter.Text = string.Join(", ", selected.Adapters);
                content.Text = selected.Body;
            };
        }
        if (form.ShowDialog() != true) return;
        await Work(() =>
        {
            Assets.Save(existing?.Id ?? Guid.NewGuid(), name.Text.Trim(), Enum.Parse<AssetKind>(SelectedKey(kind)),
                existing?.Version ?? 0, content.Text, Split(tag.Text), Split(adapter.Text));
            return Task.FromResult(L("Saved"));
        });
    }

    private async Task Deployment(SharedAsset asset, bool rollback)
    {
        if (catalog.Seats.Count == 0) { ShowStatus(L("EmptySeats"), true); return; }
        var form = Form(rollback ? "Rollback" : "Deploy");
        form.Height = 270;
        var seats = catalog.Seats.ToArray();
        var pick = form.Pick("Accounts", seats.Select(x => x.Alias + " · " + x.Name).ToArray());
        if (form.ShowDialog() != true || pick.SelectedIndex < 0) return;
        var seat = seats[pick.SelectedIndex];
        try
        {
            if (rollback)
            {
                if (!Confirm("Rollback", seat.Alias + " · " + asset.Name + "\n\n" + L("RollbackConfirm"))) return;
                await Work(() => { Assets.Rollback(seat.Id, asset.Id); return Task.FromResult(L("Saved")); }, reload: false);
                return;
            }
            var preview = Assets.Preview(asset, seat);
            if (preview.Conflict) { ShowStatus(L("DeployConflict") + " " + preview.Path, true); return; }
            var network = preview.ConnectedService is { } endpoint ? $"\n\n{endpoint}\n{L("McpConnectionConfirm")}" : "";
            var message = $"{seat.Alias} · {asset.Name} · v{asset.Version}\n\n{preview.Path}\nSHA-256  {preview.Sha256}\n\n{L("DeployConfirm")}{network}";
            if (!Confirm("Deploy", message)) return;
            await Work(() =>
            {
                Assets.Deploy(preview, authorizeConnection: preview.ConnectedService is not null);
                return Task.FromResult(L("Saved"));
            }, reload: false);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private static ScrollViewer Scrollable(UIElement element) => new() { Content = element, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private static TextBlock Note(string key) => new()
    {
        Text = L(key), TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["Secondary"],
        Margin = new Thickness(0, 7, 14, 0)
    };

    private static WrapPanel Toolbar(DockPanel dock)
    {
        var tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(tools, Dock.Top);
        dock.Children.Add(tools);
        return tools;
    }

    private Button Add(Panel panel, string label, Func<Task> action)
    {
        var button = new Button { Content = L(label) };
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
