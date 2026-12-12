using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class TrayFleetService(RegistryStore store, Adapters adapters)
{
    private const int MaxBucketsPerSeat = 16;
    private readonly SessionService sessions = new(store, adapters);
    private readonly QuotaService quota = new(store, adapters);
    private readonly QuotaRefreshGate refreshGate = new(store.Paths);

    public TraySnapshot Snapshot(bool includeResources = false, CancellationToken cancellation = default)
    {
        var catalog = ActiveCatalog(cancellation);
        var preferences = LoadPreferences();
        var now = DateTimeOffset.UtcNow;
        var accounts = catalog.Accounts.ToDictionary(x => x.Id);
        var active = catalog.Sessions.ToDictionary(x => x.SeatId);
        var buckets = catalog.Quotas.ToLookup(x => x.AccountId);
        var providers = Adapters.Providers.ToDictionary(x => x.Id, x => x.Name);
        var pending = new Dictionary<Guid, bool>();
        int known = 0, low = 0;
        var rows = new List<TraySeat>();
        foreach (var seat in catalog.Seats.Where(x => !x.Archived))
        {
            cancellation.ThrowIfCancellationRequested();
            var account = seat.AccountId is { } id ? accounts.GetValueOrDefault(id) : null;
            var readings = account is null ? [] : buckets[account.Id].OrderByDescending(x => x.Observed).ToArray();
            if (readings.Any(x => !x.IsStale(now, seat.Authentication) && x.Remaining.HasValue)) known++;
            if (readings.Any(x => !x.IsStale(now, seat.Authentication) && x.Remaining is <= 20m)) low++;
            bool refreshPending = false;
            if (account is not null && !pending.TryGetValue(account.Id, out refreshPending))
            {
                refreshPending = refreshGate.IsPending(account.Id);
                pending[account.Id] = refreshPending;
            }

            var session = active.GetValueOrDefault(seat.Id);
            rows.Add(new(seat.Id, seat.Alias, seat.Badge, seat.BadgeColor,
                (preferences.PrivacyMode ? null : SafeLabel(account?.DisplayName)) ?? seat.Alias,
                providers.GetValueOrDefault(seat.Provider, "Custom"), SafeLabel(account?.Subscription),
                State(session), refreshPending, seat.Authentication?.IdentityMismatch == true,
                readings.Take(MaxBucketsPerSeat).Select(x => new TrayQuota(SafeLabel(x.Product) ?? "Quota",
                    SafeLabel(x.Window) ?? "Window", x.Remaining, x.Reset, x.Observed, x.Source,
                    x.IsStale(now, seat.Authentication))).ToArray(),
                Math.Max(0, readings.Length - MaxBucketsPerSeat), session?.Id));
        }

        return new(now, rows.Count, rows.Count(x => x.State == TraySeatState.Running),
            rows.Count(x => x.State == TraySeatState.Standby), known, known == 0 ? null : low,
            rows.OrderBy(x => x.State == TraySeatState.Standby).ThenBy(x => x.Alias, StringComparer.OrdinalIgnoreCase).ToArray(),
            preferences, includeResources ? Measure(catalog.Sessions, cancellation) : null);
    }

    public TrayHibernatePreview PreviewHibernate(CancellationToken cancellation = default)
    {
        var catalog = ActiveCatalog(cancellation);
        var aliases = catalog.Seats.Where(x => !x.Archived).ToDictionary(x => x.Id, x => x.Alias);
        var capabilities = adapters.List().ToDictionary(x => x.Id, x => x.Capabilities);
        return new(catalog.Sessions.Where(x => aliases.ContainsKey(x.SeatId))
            .Select(x => new TrayHibernateEntry(x.SeatId, x.Id, aliases[x.SeatId], State(x), "unknown",
                capabilities.GetValueOrDefault(x.Adapter).HasFlag(Capability.GracefulClose)))
            .OrderBy(x => x.Alias, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public TrayActivationTarget ActivationTarget(TrayReviewedSession target, CancellationToken cancellation = default) =>
        sessions.FindActivationTarget(target.SeatId, target.SessionId, cancellation);

    public async Task<TrayActionResults> HibernateAsync(TrayReviewedSession[] reviewed, CancellationToken cancellation = default)
    {
        if (reviewed.Length is < 1 or > 100 ||
            reviewed.Any(x => x is null || x.SeatId == Guid.Empty || x.SessionId == Guid.Empty) ||
            reviewed.Select(x => x.SeatId).Distinct().Count() != reviewed.Length)
            throw new InputException("A unique, explicit list of reviewed sessions is required.");

        var results = new TrayActionResult[reviewed.Length];
        await Parallel.ForEachAsync(Enumerable.Range(0, reviewed.Length), new ParallelOptions
        {
            MaxDegreeOfParallelism = 4, CancellationToken = cancellation
        }, async (index, token) =>
        {
            var target = reviewed[index];
            try
            {
                var report = await sessions.StopReviewedAsync(target.SeatId, target.SessionId, token);
                results[index] = new(target.SeatId, report.Status, target.SessionId);
            }
            catch (InputException)
            {
                results[index] = new(target.SeatId, "operation-unavailable", target.SessionId);
            }
        });
        return new(results);
    }

    public async Task<TrayActionResults> RefreshAsync(CancellationToken cancellation = default)
    {
        var catalog = ActiveCatalog(cancellation);
        var running = catalog.Sessions.Where(x => x.State == SessionState.Running).Select(x => x.SeatId).ToHashSet();
        var accounts = catalog.Accounts.ToDictionary(x => x.Id);
        var candidates = catalog.Seats.Where(x => !x.Archived && x.AccountId is not null &&
            running.Contains(x.Id) && x.Adapter == "codex-cli" && accounts.ContainsKey(x.AccountId.Value))
            .GroupBy(x => x.AccountId!.Value).ToArray();

        var results = new TrayActionResult[candidates.Length][];
        await Parallel.ForEachAsync(Enumerable.Range(0, candidates.Length), new ParallelOptions
        {
            MaxDegreeOfParallelism = 2, CancellationToken = cancellation
        }, async (index, token) =>
        {
            var group = candidates[index];
            var target = group.First();
            var result = store.Active(target.Id)?.State == SessionState.Running
                ? await quota.RefreshAsync(target, accounts[group.Key], token)
                : "session-changed";
            results[index] = group.Select(x => new TrayActionResult(x.Id, result)).ToArray();
        });
        return new(results.SelectMany(x => x).ToArray());
    }

    public TrayPreferences UpdatePreferences(TrayPreferencePatch patch, CancellationToken cancellation = default) =>
        store.Paths.Locked(() =>
        {
            var current = LoadPreferences();
            var updated = new TrayPreferences(patch.PrivacyMode ?? current.PrivacyMode,
                patch.CloseBehavior ?? current.CloseBehavior, patch.StartAtSignIn ?? current.StartAtSignIn);
            if (!Enum.IsDefined(updated.CloseBehavior)) throw new InputException("Invalid tray close behavior.");
            RuntimePaths.WriteJson(store.Paths.At("tray-preferences.json"), updated);
            return updated;
        }, cancellation);

    private TrayPreferences LoadPreferences()
    {
        var file = store.Paths.At("tray-preferences.json");
        return File.Exists(file) ? RuntimePaths.ReadJson<TrayPreferences>(file, 4096) : new();
    }

    private Catalog ActiveCatalog(CancellationToken cancellation)
    {
        sessions.Recover(cancellation);
        return store.Catalog(activeSessionsOnly: true);
    }

    private TrayFleetResources Measure(IReadOnlyList<Session> active, CancellationToken cancellation)
    {
        long bytes = 0;
        int measured = 0;
        bool complete = true;
        foreach (var job in active)
        {
            cancellation.ThrowIfCancellationRequested();
            if (sessions.Resource(job) is { ProcessCount: > 0 } sample)
            {
                bytes += sample.WorkingSet;
                measured++;
                complete &= sample.Complete;
            }
            else complete = false;
        }
        return new(Environment.WorkingSet, measured == 0 && active.Count > 0 ? null : bytes,
            measured, active.Count, complete);
    }

    private static TraySeatState State(Session? session) => session?.State switch
    {
        null => TraySeatState.Standby,
        SessionState.Running => TraySeatState.Running,
        SessionState.Launching => TraySeatState.Launching,
        SessionState.Stopping => TraySeatState.Stopping,
        _ => TraySeatState.Unknown
    };

    private static string? SafeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label) || label.Length > 128 || label.Any(char.IsControl) ||
            label.IndexOfAny(['@', '\\', '/', ':']) >= 0 ||
            label.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) ||
            label.StartsWith("ghp_", StringComparison.OrdinalIgnoreCase))
            return null;
        return label.Trim();
    }
}
