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
    private static readonly string[] Pages = ["Accounts", "Sessions", "Security", "Prompts", "McpSkills", "Plugins", "ApiService", "Settings", "About"];
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? operation;
    private CancellationToken WorkToken => operation?.Token ?? lifetime.Token;
    private Catalog catalog = new([], [], [], []);
    private Settings settings = new();
    private RegistryStore? store;
    private Adapters? adapters;
    private SessionService? sessions;
    private QuotaService? quota;
    private SharedAssets? assets;
    private SeatCard[] visible = [];
    private string page = "Accounts";
    private bool ready, busy, updatingFilters, layoutQueued;
    private int columns;
    private static string L(string key) => Localization.Get(key);
    private RegistryStore Store => store!;
    private Adapters Adapters => adapters!;
    private SessionService Sessions => sessions!;
    private SharedAssets Assets => assets!;

    public MainWindow()
    {
        Localization.Set("en");
        InitializeComponent();
        ConfigureNavigation();
        Status.Text = L("Loading");
        AccountPane.IsEnabled = false;
    }

    public async void Begin(string[] args)
    {
        try
        {
            string? root = args switch
            {
                [] => null,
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
                return (registry, providers, lifecycle, registry.LoadSettings(), registry.Catalog());
            }, lifetime.Token);
            (store, adapters, sessions, settings, catalog) = opened;
            quota = new(Store, Adapters);
            assets = new(Store);
            ready = true;
            AccountPane.IsEnabled = true;
            Localization.Set(settings.Language);
            ConfigureNavigation();
            PopulateFilters();
            RenderPage();
            ShowStatus(L("Ready"));
            if (Environment.GetEnvironmentVariable("MORPHFLEX_BENCHMARK_MARKER") is { Length: > 0 } marker &&
                Rules.Identifier(marker))
            {
                Store.Paths.DirectoryAt("benchmark");
                await Dispatcher.InvokeAsync(() => RuntimePaths.Atomic(Store.Paths.At("benchmark", marker), "ready"u8, overwrite: false),
                    DispatcherPriority.ApplicationIdle);
            }
        }
        catch (Exception e) { ShowError(e); }
    }

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        base.OnClosed(e);
    }

    private void ConfigureNavigation()
    {
        Navigation.ItemsSource = Pages.Select(key => new NavEntry(key, L(key))).ToArray();
        Navigation.SelectedIndex = Array.IndexOf(Pages, page);
    }

    private void Navigation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Navigation.SelectedItem is not NavEntry nav) return;
        page = nav.Key;
        if (ready) RenderPage();
    }

    private void RenderPage()
    {
        PageTitle.Text = L(page);
        PageSubtitle.Text = L(page + "Description");
        AccountPane.Visibility = page == "Accounts" ? Visibility.Visible : Visibility.Collapsed;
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
            "Plugins" => PluginsPage(),
            "Prompts" => AssetPage([AssetKind.Prompts, AssetKind.Rules]),
            "McpSkills" => AssetPage([AssetKind.Skills, AssetKind.Mcp]),
            "ApiService" => Note("ApiUnavailable"),
            _ => Note("AboutText")
        };
    }

    private void PopulateFilters()
    {
        updatingFilters = true;
        SetOptions(ProviderFilter, [new("", L("AllProviders")), .. Platform.Adapters.Providers.Select(x => new Choice(x.Id, x.Name))]);
        SetOptions(HealthFilter, [new("", L("AllHealth")), .. Enum.GetNames<AccountState>().Select(x => new Choice(x, L(x)))]);
        SetOptions(SubscriptionFilter, [new("", L("AllSubscriptions")), .. catalog.Accounts.Select(x => x.Subscription)
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order().Select(x => new Choice(x, x))]);
        SetOptions(RunFilter, [new("", L("AnyState")), new("running", L("Running")), new("idle", L("Ready"))]);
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
        var adapterMap = Adapters.List().ToDictionary(x => x.Id);
        var quotaByAccount = catalog.Quotas.ToLookup(x => x.AccountId);
        var lastSessions = catalog.Sessions.GroupBy(x => x.SeatId).ToDictionary(x => x.Key, x => x.First());
        var sharedAccounts = catalog.Seats.Where(x => x.AccountId is not null).GroupBy(x => x.AccountId)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet();

        var matching = new List<SeatCard>();
        foreach (var seat in catalog.Seats)
        {
            var account = seat.AccountId is { } id ? accounts.GetValueOrDefault(id) : null;
            var last = lastSessions.GetValueOrDefault(seat.Id);
            var active = last?.State is SessionState.Running or SessionState.Launching or SessionState.Stopping or SessionState.Unknown;
            if (seat.Archived ||
                (provider != "" && provider != seat.Provider) ||
                (health != "" && health != (seat.Authentication?.State ?? AccountState.Unverified).ToString()) ||
                (sub != "" && !StringComparer.OrdinalIgnoreCase.Equals(sub, account?.Subscription)) ||
                (run == "running" && !active) || (run == "idle" && active)) continue;
            if (search.Length > 0 && !new[] { seat.Name, seat.Alias, seat.Provider, account?.DisplayName, account?.Email }
                .Concat(seat.Tags).Any(x => x?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true)) continue;
            var duplicate = account is not null && catalog.Accounts.Any(x => x.Id != account.Id && Rules.SameIdentity(x, account));
            matching.Add(new(seat, account, adapterMap.GetValueOrDefault(seat.Adapter), last,
                account is null ? [] : quotaByAccount[account.Id].ToArray(), settings,
                duplicate, sharedAccounts.Contains(seat.AccountId), prior.Contains(seat.Id), UpdateActions));
        }
        visible = SelectedKey(SortFilter) switch
        {
            "provider" => matching.OrderBy(x => x.Seat.Provider).ThenBy(x => x.Seat.Alias).ToArray(),
            "recent" => matching.OrderByDescending(x => x.Last?.Started).ThenBy(x => x.Seat.Alias).ToArray(),
            _ => matching.ToArray()
        };
        RegisteredCount.Text = catalog.Seats.Count(x => !x.Archived).ToString(CultureInfo.CurrentCulture);
        RunningCount.Text = catalog.Sessions.Count(x => x.State == SessionState.Running).ToString(CultureInfo.CurrentCulture);
        QuotaCount.Text = catalog.Quotas.Count(x => x.Used.HasValue).ToString(CultureInfo.CurrentCulture);
        LayoutTiles(force: true);
        EmptyState.Visibility = visible.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateActions();
    }

    private void LayoutTiles(bool force = false)
    {
        int target = settings.Compact ? 1 : AccountPane.ActualWidth >= 970 ? 3 : 2;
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
        SelectedCount.Text = $"{selection.Length} {L("Selected")}";
        LaunchSelected.IsEnabled = !busy && selection.Any(x => x.Launchable);
        RefreshQuota.IsEnabled = !busy && selection.Any(x => x.Account is not null && x.Adapter?.Capabilities.HasFlag(Capability.Quota) == true);
        ManualQuota.IsEnabled = !busy && selection is [{ Account: not null }];
        QuotaDetails.IsEnabled = !busy && selection is [{ Account: not null }];
        Shortcut.IsEnabled = !busy && selection is [{ Launchable: true, Adapter: { } a }] && a.Capabilities.HasFlag(Capability.Shortcut);
        StopSelected.IsEnabled = !busy && selection.Any(x => x.IsActive);
        DeleteSelected.IsEnabled = !busy && selection is [{ IsActive: false }];
        DeleteProfile.IsEnabled = DeleteSelected.IsEnabled;
        NewSeatButton.IsEnabled = !busy;
    }

    private async Task Reload()
    {
        catalog = await Task.Run(() => { Sessions.Recover(); return Store.Catalog(); }, WorkToken);
        PopulateFilters();
        RenderPage();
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
        Status.Foreground = (Brush)FindResource(error ? "Critical" : "Secondary");
    }
    private void ShowError(Exception exception) => ShowStatus(exception switch
    {
        InputException e => e.Message,
        OperationCanceledException => L("Cancelled"),
        UnauthorizedAccessException => L("AccessDenied"),
        IOException => L("StorageError"),
        _ => L("OperationError")
    }, error: true);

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
    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditSeat(Card(sender));
    private async void Launch_Click(object sender, RoutedEventArgs e) => await LaunchSeats([Card(sender)]);
    private async void LaunchSelected_Click(object sender, RoutedEventArgs e) => await LaunchSeats(Selected);
    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(Store.Paths.SeatDirectory(Card(sender).Seat.Id)); }
        catch (Exception ex) { ShowError(ex); }
    }
    private static SeatCard Card(object sender) => (SeatCard)((FrameworkElement)sender).DataContext;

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
        if (Selected is not [{ Account: { } account }]) return;
        var now = DateTimeOffset.Now;
        var text = catalog.Quotas.Where(x => x.AccountId == account.Id)
            .OrderByDescending(x => x.Observed).Select(x =>
            {
                var used = x.Used is { } usage ? $"{usage:0.#}% {L("Used")} / {x.Remaining:0.#}% {L("Remaining")}" : L("Unknown");
                var reset = x.Reset is { } end ? $"\n{L("Reset")} {end:g} ({x.UntilReset(now):d\\.hh\\:mm})" : "";
                return $"{x.Product} · {x.Window} · {used}\n{L(x.Source.ToString())} · {x.Observed:g}" +
                    (x.IsStale(now) ? " · " + L("Stale") : "") + reset;
            }).ToArray();
        var detail = new Window
        {
            Title = L("QuotaDetails"),
            Owner = this,
            Width = 640,
            Height = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = Scrollable(new TextBlock
            {
                Text = text.Length == 0 ? L("QuotaUnknown") : string.Join("\n\n", text),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(18)
            })
        };
        detail.ShowDialog();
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
            Store.SaveQuota(new(Guid.NewGuid(), account.Id, product.Text.Trim(), window.Text.Trim(), percentage,
                resets, DateTimeOffset.UtcNow, QuotaSource.Manual));
            return Task.FromResult(L("Saved"));
        });
    }

    private async void Shortcut_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ } picked]) return;
        await Work(() =>
        {
            var ico = SeatIcon.Write(Store.Paths, picked.Seat);
            var shortcut = Shortcuts.Create(Store.Paths, picked.Seat, Path.Combine(AppContext.BaseDirectory, "Morphflex.Launcher.exe"), ico);
            OpenFolder(Path.GetDirectoryName(shortcut)!);
            return Task.FromResult(L("ShortcutCreated"));
        }, reload: false);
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
        await StopSessions(Selected.Where(x => x.IsActive).Select(x => (x.Seat.Id, x.Seat.Alias)).ToArray(), false);

    private async void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not [{ } picked] || !Confirm("DeleteProfile", picked.Seat.Alias + "\n\n" + L("DeleteProfileConfirm"))) return;
        await Work(async () =>
        {
            await Task.Run(() => Store.DeleteProfile(picked.Seat.Id), WorkToken);
            return L("DeletedProfile");
        });
    }

    private async Task StopSessions((Guid Id, string Alias)[] picks, bool fleet)
    {
        if (picks.Length == 0) return;
        var body = string.Join(", ", picks.Select(x => x.Alias)) + "\n\n" + L("CloseReview");
        if (!Confirm(fleet ? "Hibernate" : "CloseSessions", body)) return;
        await Work(async () =>
        {
            var reports = await Task.WhenAll(picks.Select(async x =>
                (x.Alias, Report: await Sessions.StopAsync(x.Id, true, WorkToken))));
            return string.Join(" | ", reports.Select(item =>
            {
                var r = item.Report;
                var detail = r.Before is { Complete: true } before && r.After is { Complete: true } after
                    ? $" · {MiB(before.WorkingSet)} → {MiB(after.WorkingSet)} MiB" : "";
                return item.Alias + " · " + L(r.Status) + detail;
            }));
        });
    }

    private bool Confirm(string title, string body) => MessageBox.Show(this, body, L(title),
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private static double MiB(long bytes) => Math.Round(bytes / 1048576d, 1);
    private static void OpenFolder(string path)
    {
        RuntimePaths.Inspect(path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
