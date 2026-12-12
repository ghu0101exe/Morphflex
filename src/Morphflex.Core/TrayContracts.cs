namespace Morphflex.Core;

public enum TrayCloseBehavior { Close, Tray, Ask }
public enum OperatingMode { LauncherOnly, LightweightTray, DashboardOnly }
public enum TraySeatState { Standby, Launching, Running, Stopping, Unknown, AuthenticationRequired, Unavailable, Failed }

public sealed record TrayPreferences(bool PrivacyMode = true, TrayCloseBehavior CloseBehavior = TrayCloseBehavior.Close,
    bool StartAtSignIn = false, OperatingMode? Mode = null);
public sealed record TrayPreferencePatch(bool? PrivacyMode, TrayCloseBehavior? CloseBehavior, bool? StartAtSignIn,
    OperatingMode? Mode = null);
public sealed record TrayReviewedSession(Guid SeatId, Guid SessionId);
public sealed record TrayRequest(int Version, string? Operation, bool? IncludeResources, TrayReviewedSession[]? Reviewed,
    TrayPreferencePatch? Preferences, TrayReviewedSession? Target = null);

public sealed record TrayQuota(string Product, string Window, decimal? Remaining, DateTimeOffset? ResetAt,
    DateTimeOffset ObservedAt, QuotaSource Source, bool Stale);
public sealed record TraySeat(Guid SeatId, string Alias, string Badge, string BadgeColor, string DisplayName, string Provider,
    string? Subscription, TraySeatState State, bool RefreshPending, bool IdentityWarning, TrayQuota[] Quota,
    int OmittedQuotaBuckets, Guid? SessionId, bool CanRefresh = false, bool SupportsGracefulClose = false);
public sealed record TrayFleetResources(long BridgeWorkingSetBytes, long? ManagedWorkingSetBytes,
    int MeasuredJobs, int ActiveJobs, bool Complete);
public sealed record TraySnapshot(DateTimeOffset CapturedAt, int RegisteredSeats, int RunningSeats, int StandbySeats,
    int KnownQuotaSeats, int? LowQuotaSeats, TraySeat[] Seats, TrayPreferences Preferences, TrayFleetResources? Resources,
    int RegisteredAccounts = 0, string Language = "en", int OtherSeats = 0, int ActiveSessions = 0);
public sealed record TrayHibernateEntry(Guid SeatId, Guid SessionId, string Alias, TraySeatState State,
    string Activity, bool SupportsGracefulClose);
public sealed record TrayHibernatePreview(TrayHibernateEntry[] Sessions);
public sealed record TrayActionResult(Guid SeatId, string Status, Guid? SessionId = null);
public sealed record TrayActionResults(TrayActionResult[] Results);
public sealed record TrayActivationTarget(string Status, string? WindowHandle = null, int? ProcessId = null,
    string? ProcessStartFileTime = null);
