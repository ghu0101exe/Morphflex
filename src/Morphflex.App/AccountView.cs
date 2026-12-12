using System.Windows;
using System.Windows.Media;
using System.ComponentModel;
using Morphflex.Core;

namespace Morphflex.App;

internal sealed record NavEntry(string Key, string Label);
internal sealed record Choice(string Key, string Label)
{
    public override string ToString() => Label;
}
internal sealed record AccountTiles(SeatCard[] Items, int Columns, DataTemplate Template);
internal sealed record QuotaView(string Caption, string Detail, double Amount, Brush Brush);

internal sealed class SeatCard : INotifyPropertyChanged
{
    private bool selected;
    public SeatCard(Seat seat, Account? account, AdapterInfo? adapter, Session? last, QuotaBucket[] quotas, Settings settings,
        string? duplicate, bool isLinked, bool selected, Action selectionChanged)
    {
        Seat = seat;
        Account = account;
        Adapter = adapter;
        Last = last;
        this.selected = selected;
        SelectionChanged = selectionChanged;
        var color = (Color)ColorConverter.ConvertFromString(seat.BadgeColor);
        BadgeBrush = new SolidColorBrush(color);
        BadgeBrush.Freeze();
        BadgeInk = color.R * .213 + color.G * .715 + color.B * .072 > 140 ? Brushes.Black : Brushes.White;
        var provider = Morphflex.Platform.Adapters.Providers.FirstOrDefault(x => x.Id == seat.Provider)?.Name;
        ProviderLine = string.Join(" · ", new[] { account?.DisplayName ?? seat.Name, provider, account?.Subscription }.Where(x => x is not null));
        var health = seat.Authentication?.State ?? AccountState.Unverified;
        var session = IsActive ? Localization.Get(last!.State.ToString()) : Localization.Get(Launchable ? "Standby" : "Unavailable");
        StateLine = string.Join(" · ", new[] { session, Localization.Get(health.ToString()),
            seat.Authentication?.IdentityMismatch == true ? Localization.Get("identity-changed") :
            duplicate is not null ? Localization.Get(duplicate) : isLinked ? Localization.Get("Linked") : null }.Where(x => x is not null));
        StateBrush = duplicate is not null || seat.Authentication?.IdentityMismatch == true ? Tone("Warning") : IsActive ? Tone("Healthy") : Tone("Secondary");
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
            var reset = bucket.UntilReset(now);
            var detail = $"{caption}\n{Localization.Get("Source")} {Localization.Get(bucket.Source.ToString())}\n{Localization.Get("Observed")} {bucket.Observed.LocalDateTime:g}";
            if (reset is { } time)
                detail += $"\n{Localization.Get("Reset")} {bucket.Reset!.Value.LocalDateTime:g} · {time:d\\.hh\\:mm}";
            return new QuotaView(caption, detail, (double)(value ?? 0), bucket.Remaining switch
            {
                <= 10 => Tone("Critical"),
                <= 30 => Tone("Warning"),
                null => Tone("Secondary"),
                _ => Tone("Healthy")
            });
        }).ToArray();
        CompactQuota = Buckets.FirstOrDefault()?.Caption ?? QuotaCaption;
    }

    public Seat Seat { get; }
    public Account? Account { get; }
    public AdapterInfo? Adapter { get; }
    public Session? Last { get; }
    public bool IsActive => Last?.State is SessionState.Running or SessionState.Launching or SessionState.Stopping or SessionState.Unknown;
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
    public Brush BadgeInk { get; }
    public Brush StateBrush { get; }
    public string ProviderLine { get; }
    public string StateLine { get; }
    public string SelectionLabel { get; }
    public string QuotaCaption { get; }
    public string CompactQuota { get; }
    public string LastSession { get; }
    public QuotaView[] Buckets { get; }
    private static Brush Tone(string color) => (Brush)Application.Current.Resources[color];
}
