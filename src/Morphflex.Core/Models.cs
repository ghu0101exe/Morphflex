namespace Morphflex.Core;

[Flags]
public enum Capability
{
    None = 0, Web = 1, Cli = 2, Desktop = 4, SeparateProfile = 8, Parallel = 16,
    Quota = 32, Identity = 64, Shortcut = 128, GracefulClose = 256
}

public enum AccountState { Unverified, Authenticated, SignedOut, ReauthenticationRequired, Unavailable }
public enum SessionState { Launching, Running, Stopping, Stopped, Failed, Unknown }
public enum QuotaSource { Unknown, Manual, Official, SupportedLocalMetadata }
public enum AssetKind { Prompts, Rules, Skills, Mcp }

public sealed record Provider(string Id, string Name);
public sealed record AdapterInfo(string Id, string Provider, string Name, Capability Capabilities);
public sealed record Account(Guid Id, string Provider, string DisplayName, string? Email, string? Subscription,
    string? Subject, AccountState State, DateTimeOffset? Observed, string? Evidence, string? Notes = null);

public sealed record Seat(Guid Id, string Alias, string Name, string Provider, string Adapter, Guid? AccountId,
    string? WorkingDirectory, string? Executable, string? Url, string[] Arguments, string[] Tags,
    string Badge, string BadgeColor, DateTimeOffset Created, DateTimeOffset Updated, bool Archived = false,
    SeatAuthentication? Authentication = null);
public sealed record SeatAuthentication(AccountState State, DateTimeOffset Observed, string Evidence, bool IdentityMismatch = false);

public sealed record Session(Guid Id, Guid SeatId, string Adapter, string ProjectPath, SessionState State,
    string JobName, string Executable, int? RootPid, long? CreationFileTime, DateTimeOffset Started,
    DateTimeOffset? Ended = null, string? Result = null, DateTimeOffset? Changed = null);
public sealed record QuotaBucket(Guid Id, Guid AccountId, string Product, string Window, decimal? Used,
    DateTimeOffset? Reset, DateTimeOffset Observed, QuotaSource Source, string? ProviderKey = null)
{
    public decimal? Remaining => Used is { } value ? 100m - value : null;
    public bool IsStale(DateTimeOffset now) => now - Observed >= TimeSpan.FromHours(1) || Reset <= now;
    public bool IsStale(DateTimeOffset now, SeatAuthentication? check) => IsStale(now) ||
        (Source == QuotaSource.Official && check is not null &&
            (check.State != AccountState.Authenticated || check.Observed > Observed));
    public TimeSpan? UntilReset(DateTimeOffset now) => Reset is { } reset ? TimeSpan.FromTicks(Math.Max(0, (reset - now).Ticks)) : null;
}

public sealed record SharedAsset(Guid Id, string Name, AssetKind Kind, int Version, string Body,
    string Sha256, string[] Tags, string[] Adapters, DateTimeOffset Updated);
public sealed record Settings(string Language = "en", bool Compact = false, bool ShowUsed = false);
public sealed record ResourceSample(int ProcessCount, long WorkingSet, long PrivateBytes, TimeSpan Cpu, bool Complete);
public sealed record StopReport(string Status, ResourceSample? Before, ResourceSample? After);
public sealed record Catalog(IReadOnlyList<Seat> Seats, IReadOnlyList<Account> Accounts, IReadOnlyList<QuotaBucket> Quotas,
    IReadOnlyList<Session> Sessions);
