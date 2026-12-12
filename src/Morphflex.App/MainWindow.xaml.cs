using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class MainWindow : Window
{
    private bool configuringNavigation;
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer quotaClock = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
    private CancellationTokenSource? operation;
    private CancellationToken WorkToken => operation?.Token ?? lifetime.Token;
    private Catalog catalog = new([], [], [], []);
    private Settings settings = new();
    private RegistryStore? store;
    private Adapters? adapters;
    private SessionService? sessions;
    private QuotaService? quota;
    private ProfileMetadataBackup? metadataBackup;
    private IReadOnlyDictionary<string, AdapterInfo> adapterMap = new Dictionary<string, AdapterInfo>();
    private HashSet<Guid> duplicates = [];
    private HashSet<Guid> possibleDuplicates = [];
    private SeatCard[] visible = [];
    private string page = "Accounts";
    private bool ready, busy, updatingFilters, layoutQueued;
    private bool mayClose, awaitingTray;
    private int columns;
    private static string L(string key) => Localization.Get(key);
    private RegistryStore Store => store!;
    private Adapters Adapters => adapters!;
    private SessionService Sessions => sessions!;
    private ProfileMetadataBackup MetadataBackup => metadataBackup!;

    public MainWindow()
    {
        Localization.Set("en");
        InitializeComponent();
        var workArea = SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(Width, workArea.Width - 24));
        Height = Math.Max(MinHeight, Math.Min(Height, workArea.Height - 24));
        NativeTheme.Attach(this);
        quotaClock.Tick += (_, _) =>
        {
            var now = DateTimeOffset.Now;
            foreach (var card in visible) card.UpdateCountdowns(now);
        };
        StateChanged += (_, _) => UpdateQuotaClock();
        ConfigureNavigation();
        AccountPane.IsEnabled = false;
        AccountPane.Visibility = Visibility.Collapsed;
        AccountHeaderActions.IsEnabled = false;
    }

    public async void Begin(string[] args, long started)
    {
        try
        {
            string? root = args switch
            {
                [] => DashboardRuntime.PreferredRoot(),
                ["--root", var path] => path,
                _ => throw new InputException("Usage: Morphflex.exe [--root <path>]")
            };
            var opened = await Task.Run(() =>
            {
                var paths = new RuntimePaths(root);
                var registry = new RegistryStore(paths);
                var providers = new Adapters(paths);
                var lifecycle = new SessionService(registry, providers);
                lifecycle.Recover();
                return (registry, providers, lifecycle, registry.LoadSettings(), registry.Catalog(),
                    providers.List().ToDictionary(x => x.Id));
            }, lifetime.Token);
            var loadedAt = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            (store, adapters, sessions, settings, catalog, adapterMap) = opened;
            quota = new(Store, Adapters);
            metadataBackup = new(Store);
            IndexDuplicateAccounts();
            ready = true;
            TrayIntegration.MarkDashboard(this, Store.Paths);
            StartupState.Visibility = Visibility.Collapsed;
            AccountPane.IsEnabled = true;
            AccountHeaderActions.IsEnabled = true;
            if (Localization.Set(settings.Language)) ConfigureNavigation();
            PopulateFilters();
            RenderPage();
            ShowStatus(L("Ready"));
            if (Environment.GetEnvironmentVariable("MORPHFLEX_BENCHMARK_MARKER") is { Length: > 0 } marker &&
                Rules.Identifier(marker))
            {
                Store.Paths.DirectoryAt("benchmark");
                await Dispatcher.InvokeAsync(() => RuntimePaths.WriteJson(Store.Paths.At("benchmark", marker),
                    new { loadedMs = loadedAt, interactiveMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds }, overwrite: false),
                    DispatcherPriority.ApplicationIdle);
            }
        }
        catch (Exception e)
        {
            if (ready) ShowError(e);
            else
            {
                StartupMessage.Text = ErrorText(e);
                StartupHelp.Visibility = Visibility.Visible;
                RecoverRuntime.Visibility = Visibility.Visible;
            }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        quotaClock.Stop();
        base.OnClosed(e);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || mayClose || !ready) return;
        if (awaitingTray) { e.Cancel = true; return; }

        TrayCloseBehavior behavior;
        try
        {
            var preferences = new TrayFleetService(Store, Adapters).LoadPreferences();
            behavior = preferences.Mode == OperatingMode.LightweightTray ? preferences.CloseBehavior : TrayCloseBehavior.Close;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InputException or System.Text.Json.JsonException)
        {
            return;
        }
        if (behavior == TrayCloseBehavior.Close) return;
        e.Cancel = true;
        if (behavior == TrayCloseBehavior.Ask)
        {
            int choice = DialogPane.Choose(this, L("CloseDashboard"), L("CloseDashboardChoice"),
                [L("Cancel"), L("CloseDashboard"), L("KeepTray")]);
            if (choice == 0) return;
            if (choice == 1) { e.Cancel = false; return; }
        }
        awaitingTray = true;
        Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                if (await TrayIntegration.StartAndConfirmAsync(Store.Paths, lifetime.Token))
                {
                    mayClose = true;
                    Close();
                }
                else ShowStatus(L("TrayStartFailed"), true);
            }
            catch (Exception error) { ShowError(error); }
            finally { awaitingTray = false; }
        });
    }

    private void ConfigureNavigation()
    {
        configuringNavigation = true;
        NavEntry[] workspace = [Nav("Accounts", "\uE716"), Nav("Sessions", "\uE9D9")];
        NavEntry[] system = [Nav("Security", "\uE72E"), Nav("Settings", "\uE713")];
        Navigation.ItemsSource = workspace;
        SystemNavigation.ItemsSource = system;
        Navigation.SelectedItem = workspace.FirstOrDefault(x => x.Key == page);
        SystemNavigation.SelectedItem = system.FirstOrDefault(x => x.Key == page);
        configuringNavigation = false;

        static NavEntry Nav(string key, string glyph) => new(key, L(key), glyph);
    }

    private void Navigation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (configuringNavigation || e.AddedItems.Count == 0 || e.AddedItems[0] is not NavEntry nav) return;
        if (ReferenceEquals(sender, Navigation)) SystemNavigation.SelectedItem = null;
        else Navigation.SelectedItem = null;
        page = nav.Key;
        if (ready) RenderPage();
    }

    private void RenderPage()
    {
        PageTitle.Text = L(page);
        PageSubtitle.Text = L(page + "Description");
        AccountPane.Visibility = page == "Accounts" ? Visibility.Visible : Visibility.Collapsed;
        AccountHeaderActions.Visibility = AccountPane.Visibility;
        SecondaryPage.Visibility = page == "Accounts" ? Visibility.Collapsed : Visibility.Visible;
        if (page == "Accounts")
        {
            SecondaryPage.Content = null;
            RenderAccounts();
        }
        else SecondaryPage.Content = page switch
        {
            "Sessions" => SessionPage(),
            "Security" => SecurityPage(),
            "Settings" => SettingsPage(),
            _ => Note("Unavailable")
        };
        UpdateQuotaClock();
    }

    private void PopulateFilters()
    {
        updatingFilters = true;
        SetOptions(ProviderFilter, [new("", L("AllProviders")), .. Platform.Adapters.Providers.Select(x => new Choice(x.Id, x.Name))]);
        SetOptions(HealthFilter, [new("", L("AllHealth")), .. Enum.GetNames<AccountState>().Select(x => new Choice(x, L(x)))]);
        SetOptions(SubscriptionFilter, [new("", L("AllSubscriptions")), .. catalog.Accounts.Select(x => x.Subscription)
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order().Select(x => new Choice(x, x))]);
        SetOptions(RunFilter, [new("", L("AnyState")), new("running", L("Running")), new("idle", L("Standby")),
            new("unavailable", L("Unavailable")), new("other", L("OtherSeats"))]);
        SetOptions(SortFilter, [new("alias", L("Alias")), new("provider", L("Provider")), new("recent", L("Recent"))]);
        updatingFilters = false;
    }

    private static void SetOptions(ComboBox control, Choice[] options)
    {
        var previous = (control.SelectedItem as Choice)?.Key;
        control.ItemsSource = options;
        control.SelectedItem = options.FirstOrDefault(x => x.Key == previous) ?? options[0];
    }

    private void RenderAccounts()
    {
        if (!ready) return;
        var prior = visible.Where(x => x.Selected).Select(x => x.Seat.Id).ToHashSet();
        var provider = SelectedKey(ProviderFilter);
        var health = SelectedKey(HealthFilter);
        var sub = SelectedKey(SubscriptionFilter);
        var run = SelectedKey(RunFilter);
        string search = Search.Text.Trim();
        var accounts = catalog.Accounts.ToDictionary(x => x.Id);
        var quotaByAccount = catalog.Quotas.ToLookup(x => x.AccountId);
        var lastSessions = catalog.Sessions.GroupBy(x => x.SeatId).ToDictionary(x => x.Key, x => x.First());
        var sharedAccounts = catalog.Seats.Where(x => x.AccountId is not null).GroupBy(x => x.AccountId)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet();

        var matching = new List<SeatCard>();
        var fleetStates = new List<TraySeatState>();
        foreach (var seat in catalog.Seats)
        {
            if (seat.Archived) continue;
            var account = seat.AccountId is { } id ? accounts.GetValueOrDefault(id) : null;
            var last = lastSessions.GetValueOrDefault(seat.Id);
            var adapter = adapterMap.GetValueOrDefault(seat.Adapter);
            var state = FleetState.Resolve(seat, last, adapter);
            fleetStates.Add(state);
            if ((provider != "" && provider != seat.Provider) ||
                (health != "" && health != (seat.Authentication?.State ?? AccountState.Unverified).ToString()) ||
                (sub != "" && !StringComparer.OrdinalIgnoreCase.Equals(sub, account?.Subscription)) ||
                (run == "running" && state != TraySeatState.Running) ||
                (run == "idle" && state != TraySeatState.Standby) ||
                (run == "unavailable" && state != TraySeatState.Unavailable) ||
                (run == "other" && state is TraySeatState.Running or TraySeatState.Standby)) continue;
            if (search.Length > 0 && !new[] { seat.Name, seat.Alias, seat.Provider, account?.DisplayName, account?.Email }
                .Concat(seat.Tags).Any(x => x?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true)) continue;
            var duplicate = account is null ? null : duplicates.Contains(account.Id) ? "Duplicate" :
                possibleDuplicates.Contains(account.Id) ? "PossibleDuplicate" : null;
            matching.Add(new(seat, account, adapter, last,
                account is null ? [] : quotaByAccount[account.Id].ToArray(), settings,
                duplicate, sharedAccounts.Contains(seat.AccountId), prior.Contains(seat.Id), UpdateActions,
                () => seat.Appearance is { ShowBadge: true } or { Border: not null } or { Accent: not null } or { IconKey: not null }
                    ? SeatIcon.Preview(seat, SeatIcon.Load(Store.Paths, seat), 48) : null));
        }
        visible = SelectedKey(SortFilter) switch
        {
            "provider" => matching.OrderBy(x => x.Seat.Provider).ThenBy(x => x.Seat.Alias).ToArray(),
            "recent" => matching.OrderByDescending(x => x.Last?.Started).ThenBy(x => x.Seat.Alias).ToArray(),
            _ => matching.ToArray()
        };
        var totals = FleetState.Count(fleetStates);
        RegisteredCount.Text = totals.Registered.ToString(CultureInfo.CurrentCulture);
        RunningCount.Text = totals.Running.ToString(CultureInfo.CurrentCulture);
        StandbyCount.Text = totals.Standby.ToString(CultureInfo.CurrentCulture);
        OtherCount.Text = totals.Other.ToString(CultureInfo.CurrentCulture);
        LayoutTiles(force: true);
        EmptyState.Visibility = visible.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        bool hasSeats = catalog.Seats.Any(x => !x.Archived);
        EmptyTitle.Text = L(hasSeats ? "NoMatchingSeats" : "NoSeats");
        EmptyMessage.Text = L(hasSeats ? "NoMatchingSeatsHelp" : "NoSeatsHelp");
        EmptyAction.Content = L(hasSeats ? "ClearFilters" : "AddAiAccount");
        ViewSwitch.Content = L(settings.Compact ? "GridView" : "Compact");
        UpdateActions();
        UpdateQuotaClock();
    }

    private void UpdateQuotaClock() => quotaClock.IsEnabled = page == "Accounts" && WindowState != WindowState.Minimized &&
        visible.Any(card => card.Buckets.Any(bucket => bucket.HasReset));

    private void LayoutTiles(bool force = false)
    {
        int target = settings.Compact || AccountPane.ActualWidth < 610 ? 1 : AccountPane.ActualWidth >= 920 ? 3 : 2;
        if (!force && columns == target) return;
        columns = target;
        var template = (DataTemplate)FindResource(settings.Compact ? "CompactTile" : "CardTile");
        SeatsView.ItemsSource = visible.Chunk(columns).Select(row => new AccountTiles(row, columns, template)).ToArray();
    }

    private void Account_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!ready || layoutQueued || !e.WidthChanged) return;
        layoutQueued = true;
        Dispatcher.BeginInvoke(() => { layoutQueued = false; LayoutTiles(); }, DispatcherPriority.Background);
    }

    private static string SelectedKey(ComboBox box) => (box.SelectedItem as Choice)?.Key ?? "";
    private SeatCard[] Selected => visible.Where(x => x.Selected).ToArray();

    private void UpdateActions()
    {
        var selection = Selected;
        SelectionBar.Visibility = selection.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        SelectedCount.Text = $"{selection.Length} {L("Selected")}";
        LaunchSelected.IsEnabled = !busy && selection.Any(x => x.Launchable);
        ActivateSelected.IsEnabled = !busy && selection is [{ Last.State: SessionState.Running }];
        CodexSignIn.IsEnabled = !busy && selection is [{ Seat.Adapter: "codex-cli", IsActive: false }];
        RefreshQuota.IsEnabled = !busy && selection.Any(x => x.Account is not null && x.Adapter?.Capabilities.HasFlag(Capability.Quota) == true);
        ManualQuota.IsEnabled = !busy && selection is [{ Account: not null }];
        QuotaDetails.IsEnabled = !busy && selection is [{ Account: not null }];
        Shortcut.IsEnabled = !busy && selection is [{ Launchable: true, Adapter: { } a }] && a.Capabilities.HasFlag(Capability.Shortcut);
        StopSelected.IsEnabled = !busy && selection.Any(x => x.IsActive);
        DeleteSelected.IsEnabled = !busy && selection is [{ IsActive: false }];
        DeleteProfile.IsEnabled = DeleteSelected.IsEnabled;
        AccountHeaderActions.IsEnabled = ready && !busy;
    }

    private async Task Reload()
    {
        var token = WorkToken;
        (catalog, adapterMap) = await Task.Run(() =>
        {
            Sessions.Recover(token);
            return (Store.Catalog(), Adapters.List().ToDictionary(x => x.Id));
        }, token);
        IndexDuplicateAccounts();
        PopulateFilters();
        RenderPage();
    }

    private void IndexDuplicateAccounts()
    {
        duplicates = catalog.Accounts.Where(account => catalog.Accounts.Any(other =>
            other.Id != account.Id && Rules.SameIdentity(other, account))).Select(x => x.Id).ToHashSet();
        possibleDuplicates = catalog.Accounts.Where(account => !string.IsNullOrWhiteSpace(account.Email) &&
            catalog.Accounts.Any(other => other.Id != account.Id && other.Provider == account.Provider &&
                (other.State == AccountState.Unverified || account.State == AccountState.Unverified) &&
                StringComparer.OrdinalIgnoreCase.Equals(account.Email.Trim(), other.Email?.Trim())))
            .Select(x => x.Id).ToHashSet();
    }

    private async Task Work(Func<Task<string>> action, bool reload = true)
    {
        if (!ready || busy) return;
        busy = true;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        operation = linked;
        CancelWork.Visibility = Visibility.Visible;
        UpdateActions();
        ShowStatus(L("Working"));
        try
        {
            var result = await action();
            if (reload) await Reload();
            ShowStatus(result);
        }
        catch (Exception e) { ShowError(e); }
        finally
        {
            operation = null;
            busy = false;
            CancelWork.Visibility = Visibility.Collapsed;
            UpdateActions();
        }
    }

    private void ShowStatus(string message, bool error = false)
    {
        Status.Text = message;
        Status.SetResourceReference(TextBlock.ForegroundProperty, error ? "Critical" : "Secondary");
    }
    private void ShowError(Exception exception) => ShowStatus(ErrorText(exception), error: true);

    private static string ErrorText(Exception exception) => exception switch
    {
        InputException e => e.Message,
        OperationCanceledException => L("Cancelled"),
        UnauthorizedAccessException => L("AccessDenied"),
        IOException => L("StorageError"),
        _ => L("OperationError")
    };

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (ready && !updatingFilters) RenderAccounts();
    }
    private void CancelWork_Click(object sender, RoutedEventArgs e) => operation?.Cancel();
    private void SelectVisible_Click(object sender, RoutedEventArgs e)
    {
        var select = visible.Any(x => !x.Selected);
        foreach (var item in visible) item.SetSelected(select);
        UpdateActions();
    }
    private async void Compact_Click(object sender, RoutedEventArgs e) => await Work(() =>
    {
        settings = settings with { Compact = !settings.Compact };
        Store.SaveSettings(settings);
        RenderAccounts();
        return Task.FromResult(L("Saved"));
    }, reload: false);
    private async void Reload_Click(object sender, RoutedEventArgs e) => await Work(() => Task.FromResult(L("Reloaded")));
    private async void NewSeat_Click(object sender, RoutedEventArgs e) => await EditSeat(null);
    private async void AddAiAccount_Click(object sender, RoutedEventArgs e) => await AddAiAccount();
    private async void EmptyAction_Click(object sender, RoutedEventArgs e)
    {
        if (!catalog.Seats.Any(x => !x.Archived)) { await AddAiAccount(); return; }
        updatingFilters = true;
        Search.Clear();
        foreach (var filter in new[] { ProviderFilter, HealthFilter, SubscriptionFilter, RunFilter, SortFilter })
            filter.SelectedIndex = 0;
        updatingFilters = false;
        RenderAccounts();
    }
    private async void NewAccount_Click(object sender, RoutedEventArgs e) => await EditNewAccount();
    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditSeat(Card(sender));
    private async void Launch_Click(object sender, RoutedEventArgs e) => await LaunchSeats([Card(sender)]);
    private async void LaunchSelected_Click(object sender, RoutedEventArgs e) => await LaunchSeats(Selected);
    private async void ActivateSelected_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is [{ Last: { State: SessionState.Running } session }]) await ActivateSeat(session);
    }

    private async Task ActivateSeat(Session session)
    {
        await Work(async () =>
        {
            var token = WorkToken;
            var target = await Task.Run(() => Sessions.FindActivationTarget(session.SeatId, session.Id, token), token);
            if (target.Status != "available") return L(target.Status);
            return L(SessionService.TryActivate(target) ? "WindowActivated" : "WindowActivationBlocked");
        }, reload: false);
    }

    private async void CodexSignIn_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ Seat.Adapter: "codex-cli", IsActive: false } picked]) return;
        int method = DialogPane.Choose(this, L("CodexSignIn"), picked.Seat.Alias + "\n\n" + L("CodexSignInChoice"),
            [L("Cancel"), L("BrowserSignIn"), L("DeviceSignIn")]);
        if (method <= 0) return;
        await Work(async () =>
        {
            var token = WorkToken;
            if (method == 1)
            {
                if (!await ShowCodexBrowserSignIn(picked.Seat.Id, token)) return L("Cancelled");
                return picked.Account is { } account
                    ? L(await quota!.RefreshAsync(picked.Seat, account, token)) : L("BrowserSignInComplete");
            }
            await Task.Run(() => Sessions.SignInCodex(picked.Seat.Id, deviceCode: true, token), token);
            return L("CodexSignInStarted");
        });
    }
    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(Store.Paths.SeatDirectory(Card(sender).Seat.Id)); }
        catch (Exception ex) { ShowError(ex); }
    }
    private static SeatCard Card(object sender) => (SeatCard)((FrameworkElement)sender).DataContext;

    private void OpenSeatMenu_Click(object sender, RoutedEventArgs e)
    {
        var card = Card(sender);
        var anchor = (FrameworkElement)sender;
        var menu = new ContextMenu { PlacementTarget = anchor, DataContext = card };
        AddItem("Edit", Edit_Click, !card.IsActive);
        if (card.Seat.Adapter == "codex-cli")
        {
            AddItem("OpenCodexProject", async (_, _) => await OpenCodexProject(card, resume: false), !card.IsActive);
            AddItem("ResumeCodexProject", async (_, _) => await OpenCodexProject(card, resume: true), !card.IsActive);
        }
        AddItem("SeatAppearance", async (_, _) => await EditAppearance(card));
        AddItem("Folder", Folder_Click);
        AddItem("ActivateWindow", (_, _) => SelectAndInvoke(ActivateSelected_Click), card.Last?.State == SessionState.Running);
        AddItem("CodexSignIn", (_, _) => SelectAndInvoke(CodexSignIn_Click), card.Seat.Adapter == "codex-cli" && !card.IsActive);
        AddItem("RefreshQuota", (_, _) => SelectAndInvoke(RefreshQuota_Click),
            card.Account is not null && card.Adapter?.Capabilities.HasFlag(Capability.Quota) == true);
        AddItem("QuotaDetails", (_, _) => SelectAndInvoke(QuotaDetails_Click), card.Account is not null);
        AddItem("Shortcut", (_, _) => SelectAndInvoke(Shortcut_Click), card.Adapter?.Capabilities.HasFlag(Capability.Shortcut) == true);
        menu.IsOpen = true;

        void AddItem(string key, RoutedEventHandler action, bool available = true)
        {
            var item = new MenuItem { Header = L(key), IsEnabled = ready && !busy && available };
            item.Click += action;
            menu.Items.Add(item);
        }
        void SelectAndInvoke(RoutedEventHandler action)
        {
            foreach (var item in visible) item.SetSelected(ReferenceEquals(item, card));
            UpdateActions();
            action(anchor, new RoutedEventArgs());
        }
    }

    private async Task OpenCodexProject(SeatCard card, bool resume)
    {
        var title = L(resume ? "ResumeCodexProject" : "OpenCodexProject");
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = title };
        if (card.Seat.WorkingDirectory is { } folder && Directory.Exists(folder)) picker.InitialDirectory = folder;
        if (picker.ShowDialog(this) != true) return;
        var project = picker.FolderName;
        await Work(async () =>
        {
            var token = WorkToken;
            await Task.Run(() => Sessions.LaunchCodexProject(card.Seat.Id, project, resume, token), token);
            return $"{card.Seat.Alias} · {L("CodexProjectOpened")}";
        });
    }

    private async Task LaunchSeats(IEnumerable<SeatCard> cards)
    {
        var selected = cards.Where(x => x.Launchable).ToArray();
        await Work(async () =>
        {
            var lines = await Task.Run(() => selected.Select(card =>
            {
                try { return $"{card.Seat.Alias} · {L(Sessions.Launch(card.Seat.Id, WorkToken).State.ToString())}"; }
                catch (InputException ex) { return $"{card.Seat.Alias} · {ex.Message}"; }
            }).ToArray(), WorkToken);
            return string.Join(" | ", lines);
        });
    }

    private async void RefreshQuota_Click(object sender, RoutedEventArgs e)
    {
        var picks = Selected.Where(x => x.Account is not null && x.Adapter?.Capabilities.HasFlag(Capability.Quota) == true)
            .DistinctBy(x => x.Account!.Id).ToArray();
        if (picks.Length == 0 || !Confirm("RefreshQuota", L("ProviderRequest"))) return;
        await Work(async () =>
        {
            var results = await Task.WhenAll(picks.Select(async x =>
                $"{x.Seat.Alias} · {L(await quota!.RefreshAsync(x.Seat, x.Account!, WorkToken))}"));
            return string.Join(" | ", results);
        });
    }
    private void QuotaDetails_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ Account: { } account } selected]) return;
        var buckets = catalog.Quotas.Where(x => x.AccountId == account.Id).OrderByDescending(x => x.Observed).ToArray();
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18) };
        var detail = new Window
        {
            Title = L("QuotaDetails"),
            Owner = this,
            Width = 640,
            Height = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = Scrollable(summary)
        };
        NativeTheme.Attach(detail);
        var clock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
        clock.Tick += (_, _) => RenderDetails();
        RenderDetails();
        if (buckets.Length > 0) clock.Start();
        try { detail.ShowDialog(); }
        finally { clock.Stop(); }

        void RenderDetails()
        {
            var now = DateTimeOffset.Now;
            var auth = selected.Seat.Authentication;
            var lastCheck = auth is null ? "" : $"\n{L("LastAccountCheck")} {auth.Observed.LocalDateTime:g}";
            var text = buckets.Select(x =>
            {
                var used = x.Used is { } usage ? $"{usage:0.#}% {L("Used")} / {x.Remaining:0.#}% {L("Remaining")}" : L("Unknown");
                var reset = x.Reset is { } end ? $"\n{L("Reset")} {end.LocalDateTime:g} ({x.UntilReset(now):d\\.hh\\:mm})" : "";
                return $"{x.Product} · {x.Window} · {used}\n{L(x.Source.ToString())} · {x.Observed.LocalDateTime:g}" +
                    (x.IsStale(now, auth) ? " · " + L("Stale") : "") + reset;
            });
            summary.Text = selected.Seat.Alias + " · " + account.DisplayName + "\n" +
                string.Join(" · ", new[] { L((auth?.State ?? AccountState.Unverified).ToString()), account.Email,
                    account.Subscription }.OfType<string>()) + lastCheck + "\n\n" +
                (buckets.Length == 0 ? L("QuotaUnknown") : string.Join("\n\n", text));
        }
    }
    private async void ManualQuota_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ Account: { } account }]) return;
        var form = Form("ManualQuota");
        var product = form.Text("Product", "Codex");
        var window = form.Text("Window");
        var used = form.Text("UsedPercent");
        var reset = form.Text("ResetFormat");
        if (form.ShowDialog() != true) return;
        await Work(() =>
        {
            decimal? percentage = string.IsNullOrWhiteSpace(used.Text) ? null :
                decimal.TryParse(used.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var number) ? number :
                throw new InputException(L("InvalidPercent"));
            DateTimeOffset? resets = string.IsNullOrWhiteSpace(reset.Text) ? null :
                DateTimeOffset.TryParse(reset.Text, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out var when) ? when :
                throw new InputException(L("InvalidDate"));
            var previous = catalog.Quotas.Where(x => x.AccountId == account.Id && x.Source == QuotaSource.Manual &&
                x.Product.Equals(product.Text.Trim(), StringComparison.OrdinalIgnoreCase) &&
                x.Window.Equals(window.Text.Trim(), StringComparison.OrdinalIgnoreCase)).MaxBy(x => x.Observed);
            Store.SaveQuota(new(previous?.Id ?? Guid.NewGuid(), account.Id, product.Text.Trim(), window.Text.Trim(), percentage,
                resets, DateTimeOffset.UtcNow, QuotaSource.Manual));
            return Task.FromResult(L("Saved"));
        });
    }

    private async void Shortcut_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ } picked]) return;
        await Work(async () =>
        {
            var ico = SeatIcon.Write(Store.Paths, picked.Seat);
            var target = await BrowserTarget(picked);
            var shortcut = Shortcuts.Create(Store.Paths, picked.Seat, Path.Combine(AppContext.BaseDirectory, "Morphflex.Launcher.exe"), ico, target);
            OpenFolder(Path.GetDirectoryName(shortcut)!);
            return L("ShortcutCreated");
        }, reload: false);
    }

    private async Task<TrayActivationTarget?> BrowserTarget(SeatCard card)
    {
        if (card.Adapter?.Capabilities.HasFlag(Capability.Web) != true || card.Last is not { State: SessionState.Running } session)
            return null;
        var token = WorkToken;
        return await Task.Run(() => Sessions.FindActivationTarget(card.Seat.Id, session.Id, token), token);
    }
    private async void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ } picked] || !Confirm("Remove", $"{picked.Seat.Alias}\n\n{L("RemoveConfirm")}")) return;
        await Work(() =>
        {
            Store.RemoveSeat(picked.Seat.Id);
            return Task.FromResult(L("Removed"));
        });
    }
    private async void StopSelected_Click(object sender, RoutedEventArgs e) =>
        await StopSessions(Selected.Where(x => x.IsActive).Select(x => (x.Last!, x.Seat.Alias)).ToArray(), false);

    private async void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ } picked] || !Confirm("DeleteProfile", picked.Seat.Alias + "\n\n" + L("DeleteProfileConfirm"))) return;
        await Work(async () =>
        {
            await Task.Run(() => Store.DeleteProfile(picked.Seat.Id), WorkToken);
            return L("DeletedProfile");
        });
    }

    private async Task StopSessions((Session Session, string Alias)[] picks, bool fleet)
    {
        if (picks.Length == 0) return;
        var body = string.Join("\n", picks.Select(x => $"{x.Alias} · {L(x.Session.State.ToString())}" +
            (adapterMap.GetValueOrDefault(x.Session.Adapter)?.Capabilities.HasFlag(Capability.GracefulClose) == true
                ? "" : $" · {L("close-in-provider")}"))) + "\n\n" + L("CloseReview");
        if (!Confirm(fleet ? "Hibernate" : "CloseSessions", body)) return;
        await Work(async () =>
        {
            var reports = await Task.WhenAll(picks.Select(async x =>
                (x.Alias, Report: await Sessions.StopReviewedAsync(x.Session.SeatId, x.Session.Id, WorkToken))));
            return string.Join(" | ", reports.Select(item =>
            {
                var r = item.Report;
                var detail = r.Before is { Complete: true } before && r.After is { Complete: true } after
                    ? $" · {MiB(before.WorkingSet)} → {MiB(after.WorkingSet)} MiB" : "";
                return item.Alias + " · " + L(r.Status) + detail;
            }));
        });
    }

    private bool Confirm(string title, string body) => DialogPane.Choose(this, L(title), body, [L("Cancel"), L(title)]) == 1;

    private static double MiB(long bytes) => Math.Round(bytes / 1048576d, 1);
    private static void OpenFolder(string path)
    {
        RuntimePaths.Inspect(path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
