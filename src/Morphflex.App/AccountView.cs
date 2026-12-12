using System.Windows;
using System.Windows.Media;
using System.ComponentModel;
using Morphflex.Core;

namespace Morphflex.App;

internal sealed record NavEntry(string Key, string Label, string Glyph);
internal sealed record Choice(string Key, string Label)
{
    public override string ToString() => Label;
}
internal sealed record AccountTiles(SeatCard[] Items, int Columns, DataTemplate Template);
internal sealed class QuotaView : INotifyPropertyChanged
{
    private readonly string label;
    private readonly string description;
    private readonly QuotaBucket bucket;

    public QuotaView(string label, string description, QuotaBucket bucket, double? amount, Brush brush)
    {
        this.label = label;
        this.description = description;
        this.bucket = bucket;
        Caption = label;
        Detail = description;
        Amount = amount ?? 0;
        MeterVisibility = amount.HasValue ? Visibility.Visible : Visibility.Collapsed;
        Brush = brush;
    }

    public string Caption { get; private set; }
    public string Detail { get; private set; }
    public double Amount { get; }
    public Brush Brush { get; }
    public Visibility MeterVisibility { get; }
    public bool HasReset => bucket.Reset.HasValue;
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool UpdateReset(DateTimeOffset now)
    {
        if (bucket.UntilReset(now) is not { } remaining) return false;
        var clock = remaining.Days > 0 ? remaining.ToString(@"d\.hh\:mm") : remaining.ToString(@"hh\:mm");
        var countdown = remaining == TimeSpan.Zero ? Localization.Get("ResetElapsed") :
            $"{Localization.Get("ResetIn")} {clock}";
        var updated = $"{label} · {countdown}";
        if (Caption == updated) return false;
        Caption = updated;
        Detail = $"{description}\n{Localization.Get("Reset")} {bucket.Reset!.Value.LocalDateTime:g} · {countdown}";
        PropertyChanged?.Invoke(this, new(nameof(Caption)));
        PropertyChanged?.Invoke(this, new(nameof(Detail)));
        return true;
    }
}

internal sealed class SeatCard : INotifyPropertyChanged
{
    private bool selected;
    private readonly Func<ImageSource?> renderAppearance;
    private ImageSource? appearanceIcon;
    private bool appearanceLoaded;
    public SeatCard(Seat seat, Account? account, AdapterInfo? adapter, Session? last, QuotaBucket[] quotas, Settings settings,
        string? duplicate, bool isLinked, bool selected, Action selectionChanged, Func<ImageSource?> renderAppearance)
    {
        Seat = seat;
        Account = account;
        Adapter = adapter;
        Last = last;
        this.selected = selected;
        SelectionChanged = selectionChanged;
        this.renderAppearance = renderAppearance;
        var color = (Color)ColorConverter.ConvertFromString(seat.BadgeColor);
        BadgeBrush = new SolidColorBrush(color);
        BadgeBrush.Freeze();
        var provider = Morphflex.Platform.Adapters.Providers.FirstOrDefault(x => x.Id == seat.Provider)?.Name;
        ProviderGeometry = Application.Current.TryFindResource("Provider." + seat.Provider) as Geometry;
        ProviderMark = seat.Provider == "xai" ? "xAI" : seat.Badge;
        Identity = account?.DisplayName ?? seat.Name;
        ProviderLine = string.Join(" · ", new[] { provider, account?.Subscription }.Where(x => x is not null));
        var health = seat.Authentication?.State ?? AccountState.Unverified;
        var state = FleetState.Resolve(seat, last, adapter);
        var session = Localization.Get(state.ToString());
        StateLine = string.Join(" · ", new[] { session, Localization.Get(health.ToString()),
            seat.Authentication?.IdentityMismatch == true ? Localization.Get("identity-changed") :
            duplicate is not null ? Localization.Get(duplicate) : isLinked ? Localization.Get("Linked") : null }.Where(x => x is not null));
        StateTone = duplicate is not null || seat.Authentication?.IdentityMismatch == true ||
            health is AccountState.ReauthenticationRequired or AccountState.Unavailable ||
            state is TraySeatState.Unknown or TraySeatState.Unavailable or TraySeatState.Failed
            ? "Warning" : state == TraySeatState.Running ? "Healthy" : "Secondary";
        SelectionLabel = Localization.Get("Select") + " " + seat.Alias;
        LastSession = last is null ? Localization.Get("NoSession") : Localization.Get("LastSession") + " " + last.Started.LocalDateTime.ToString("g");
        var now = DateTimeOffset.Now;
        QuotaCaption = quotas.Length == 0 ? Localization.Get("QuotaUnknown") :
            Localization.Get("Observed") + " " + quotas.Max(x => x.Observed).LocalDateTime.ToString("g") +
            (quotas.Any(x => x.IsStale(now, seat.Authentication)) ? " · " + Localization.Get("Stale") : "");
        Buckets = quotas.OrderByDescending(x => x.Observed).Take(2).Select(bucket =>
        {
            var value = settings.ShowUsed ? bucket.Used : bucket.Remaining;
            var text = value is { } pct ? $"{pct:0.#}% {Localization.Get(settings.ShowUsed ? "Used" : "Remaining")}" : Localization.Get("Unknown");
            var caption = $"{bucket.Product} · {bucket.Window} · {text}";
            var detail = $"{caption}\n{Localization.Get("Source")} {Localization.Get(bucket.Source.ToString())}\n{Localization.Get("Observed")} {bucket.Observed.LocalDateTime:g}";
            var meter = new QuotaView(caption, detail, bucket, (double?)value, bucket.Remaining switch
            {
                <= 10 => Tone("Critical"),
                <= 30 => Tone("Warning"),
                null => Tone("Secondary"),
                _ => Tone("Healthy")
            });
            meter.UpdateReset(now);
            return meter;
        }).ToArray();
    }

    public Seat Seat { get; }
    public Account? Account { get; }
    public AdapterInfo? Adapter { get; }
    public Session? Last { get; }
    public bool IsActive => FleetState.IsActive(Last);
    public bool Editable => !IsActive;
    public bool Launchable => !Seat.Archived && Adapter?.Capabilities is { } flags && flags != Capability.None;
    public string LaunchLabel => Localization.Get(Adapter?.Capabilities switch
    {
        { } flags when flags.HasFlag(Capability.Web) => "Web",
        { } flags when flags.HasFlag(Capability.Cli) => "CLI",
        { } flags when flags.HasFlag(Capability.Desktop) => "Desktop",
        _ => "Launch"
    });
    public bool Selected
    {
        get => selected;
        set { if (selected == value) return; selected = value; SelectionChanged(); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetSelected(bool value)
    {
        if (selected == value) return;
        selected = value;
        PropertyChanged?.Invoke(this, new(nameof(Selected)));
    }
    private Action SelectionChanged { get; }
    public Brush BadgeBrush { get; }
    public Geometry? ProviderGeometry { get; }
    public ImageSource? AppearanceIcon
    {
        get
        {
            if (!appearanceLoaded)
            {
                appearanceIcon = renderAppearance();
                appearanceLoaded = true;
            }
            return appearanceIcon;
        }
    }
    public string ProviderMark { get; }
    public string Identity { get; }
    public string StateTone { get; }
    public string ProviderLine { get; }
    public string StateLine { get; }
    public string SelectionLabel { get; }
    public string QuotaCaption { get; }
    public string CompactQuota => Buckets.FirstOrDefault()?.Caption ?? QuotaCaption;
    public string LastSession { get; }
    public QuotaView[] Buckets { get; }

    public void UpdateCountdowns(DateTimeOffset now)
    {
        for (int i = 0; i < Buckets.Length; i++)
        {
            if (Buckets[i].UpdateReset(now) && i == 0) PropertyChanged?.Invoke(this, new(nameof(CompactQuota)));
        }
    }
    private static Brush Tone(string color) => (Brush)Application.Current.Resources[color];
}
