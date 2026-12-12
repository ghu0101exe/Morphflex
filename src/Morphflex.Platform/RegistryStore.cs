using System.Text.Json;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class RegistryStore
{
    public RuntimePaths Paths { get; }

    public RegistryStore(RuntimePaths paths)
    {
        Paths = paths;
        paths.DirectoryAt("data");
        using var db = Open();
        if (db.Query("PRAGMA user_version;").Single() == "1") return;
        db.Transaction(() =>
        {
            var schema = db.Query("PRAGMA user_version;").Single();
            if (schema == "1") return 0;
            if (schema != "0") throw new InputException("This registry requires a newer version of MORPHFLEX.");
            db.Script("""
                CREATE TABLE accounts(id TEXT PRIMARY KEY, provider TEXT NOT NULL, json TEXT NOT NULL);
                CREATE TABLE seats(id TEXT PRIMARY KEY, alias TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    account TEXT REFERENCES accounts(id), json TEXT NOT NULL);
                CREATE TABLE sessions(id TEXT PRIMARY KEY, seat TEXT NOT NULL REFERENCES seats(id) ON DELETE CASCADE,
                    active INTEGER NOT NULL, started TEXT NOT NULL, json TEXT NOT NULL);
                CREATE UNIQUE INDEX active_seat ON sessions(seat) WHERE active=1;
                CREATE TABLE quotas(id TEXT PRIMARY KEY, account TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
                    source TEXT NOT NULL, json TEXT NOT NULL);
                PRAGMA user_version=1;
                """);
            return 0;
        });
    }

    private Sqlite Open()
    {
        Paths.At("data", "morphflex.db-journal");
        Paths.At("data", "morphflex.db-wal");
        Paths.At("data", "morphflex.db-shm");
        return new Sqlite(Paths.At("data", "morphflex.db"));
    }
    private static string Id(Guid value) => value.ToString("N");
    private static string Pack<T>(T item) => JsonSerializer.Serialize(item, RuntimePaths.Json);
    private static IReadOnlyList<T> Read<T>(Sqlite db, string query, params string?[] args) =>
        db.Query(query, args).Select(value => JsonSerializer.Deserialize<T>(value, RuntimePaths.Json)!).ToArray();

    public Catalog Catalog(bool activeSessionsOnly = false, bool latestSessionPerSeat = false)
    {
        using var db = Open();
        db.Script("BEGIN;");
        const string rankedSessions = """
            WITH ranked AS (SELECT json,
                ROW_NUMBER() OVER (PARTITION BY seat ORDER BY active DESC, started DESC, id DESC) AS per_seat,
                ROW_NUMBER() OVER (ORDER BY active DESC, started DESC, id DESC) AS recent FROM sessions)
            """;
        return new(Read<Seat>(db, "SELECT json FROM seats ORDER BY alias"),
            Read<Account>(db, "SELECT json FROM accounts ORDER BY provider"),
            Read<QuotaBucket>(db, "SELECT json FROM quotas"),
            Read<Session>(db, activeSessionsOnly ? "SELECT json FROM sessions WHERE active=1 ORDER BY started DESC" :
                rankedSessions + (latestSessionPerSeat ? " SELECT json FROM ranked WHERE per_seat=1" :
                    " SELECT json FROM ranked WHERE per_seat=1 OR recent<=2000 ORDER BY recent")));
    }

    public Seat? Seat(Guid id)
    {
        using var db = Open();
        return Read<Seat>(db, "SELECT json FROM seats WHERE id=?", Id(id)).SingleOrDefault();
    }

    public void CreateAccount(Account account) => Paths.Locked(() =>
    {
        using var db = Open();
        if (account.Id == Guid.Empty || account.State != AccountState.Unverified || account.Observed.HasValue ||
            account.Subject is not null || account.Evidence is not null ||
            !Adapters.Providers.Any(x => x.Id == account.Provider))
            throw new InputException("A local account record must start with an unverified identity and a supported provider.");
        db.Transaction(() =>
        {
            if (db.Query("SELECT id FROM accounts WHERE id=?", Id(account.Id)).Count > 0)
                throw new InputException("An account already uses this identity.");
            SaveAccount(db, account);
            return 0;
        });
        return 0;
    });

    public IReadOnlyList<Session> Active()
    {
        using var db = Open();
        return Read<Session>(db, "SELECT json FROM sessions WHERE active=1 ORDER BY started");
    }

    public Session? Active(Guid seatId)
    {
        using var db = Open();
        return Read<Session>(db, "SELECT json FROM sessions WHERE seat=? AND active=1", Id(seatId)).SingleOrDefault();
    }

    public void SaveSeat(Seat seat, Account? account = null)
    {
        Rules.ValidateSeat(seat);
        Paths.Locked(() =>
        {
            if (Active(seat.Id) is not null) throw new InputException("Close the active session before editing this seat.");
            var old = Seat(seat.Id);
            var sameProfile = old?.Adapter == seat.Adapter && old.AccountId == seat.AccountId;
            if (old is not null && !sameProfile &&
                (Directory.Exists(Paths.BrowserDirectory(seat.Id)) ||
                 new[] { "home", "ide" }.Any(x => Directory.Exists(Paths.At("seats", Id(seat.Id), x)))))
                throw new InputException("Create a new seat for another adapter or account when the current seat has a profile.");
            seat = seat with { Authentication = sameProfile ? old?.Authentication : null };
            Paths.SeatDirectory(seat.Id);
            using var db = Open();
            db.Transaction(() =>
            {
                if (account is not null)
                {
                    if (account.Id != seat.AccountId || account.Provider != seat.Provider)
                        throw new InputException("The seat and account must use the same provider.");
                    var current = Read<Account>(db, "SELECT json FROM accounts WHERE id=?", Id(account.Id)).SingleOrDefault();
                    SaveAccount(db, current?.Observed is not null ? current with { DisplayName = account.DisplayName } : account);
                }
                if (seat.AccountId is { } linked && db.Query("SELECT provider FROM accounts WHERE id=?", Id(linked)).SingleOrDefault() != seat.Provider)
                    throw new InputException("Select an account for the seat's provider.");
                db.Execute("""
                    INSERT INTO seats(id,alias,account,json) VALUES(?,?,?,?)
                    ON CONFLICT(id) DO UPDATE SET alias=excluded.alias,account=excluded.account,json=excluded.json
                    """, Id(seat.Id), seat.Alias, seat.AccountId?.ToString("N"), Pack(seat));
                return 0;
            });
            WriteSeatManifest(seat);
            return 0;
        });
    }

    public void WriteSeatManifest(Seat seat) => RuntimePaths.WriteJson(Paths.At("seats", Id(seat.Id), "seat.json"),
        new { schema = 1, seat.Id, seat.Alias, seat.Provider, seat.Adapter, seat.Updated });

    public Seat UpdateAppearance(Guid id, string alias, string badge, string badgeColor, SeatAppearance? appearance) =>
        Paths.Locked(() =>
        {
            var current = Seat(id) ?? throw new InputException("Seat not found.");
            var seat = current with
            {
                Alias = alias, Badge = badge, BadgeColor = badgeColor, Appearance = appearance,
                Updated = DateTimeOffset.UtcNow
            };
            Rules.ValidateSeat(seat);
            if (appearance?.IconKey is { } key && !File.Exists(Paths.At("seats", Id(id), "icons", key + ".png")))
                throw new InputException("The imported seat icon could not be found.");
            using var db = Open();
            db.Execute("UPDATE seats SET alias=?, json=? WHERE id=?", seat.Alias, Pack(seat), Id(id));
            WriteSeatManifest(seat);
            Audit("seat-appearance-saved");
            return seat;
        });

    public void RemoveSeat(Guid id) => Paths.Locked(() =>
    {
        using var db = Open();
        db.Transaction(() =>
        {
            if (Read<Session>(db, "SELECT json FROM sessions WHERE seat=? AND active=1", Id(id)).Count > 0)
                throw new InputException("Close the active session before removing this seat.");
            db.Execute("DELETE FROM seats WHERE id=?", Id(id));
            return 0;
        });
        Audit("seat-removed");
        return 0;
    });

    public void DeleteProfile(Guid id) => Paths.Locked(() =>
    {
        var seat = Seat(id) ?? throw new InputException("Seat not found.");
        if (Active(id) is not null) throw new InputException("Close the active session before deleting its local profile.");
        if (seat.AccountId is { } account && new QuotaRefreshGate(Paths).IsPending(account))
            throw new InputException("Wait for quota refresh to finish before deleting this profile.");
        var source = Paths.At("seats", Id(id));
        if (!Directory.Exists(source)) return 0;
        var pending = new Stack<string>();
        pending.Push(source);
        while (pending.TryPop(out var directory))
        {
            RuntimePaths.Inspect(directory);
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                var flags = File.GetAttributes(entry);
                if (flags.HasFlag(FileAttributes.ReparsePoint))
                    throw new InputException("A reparse point is present in this profile. The deletion was skipped.");
                if (flags.HasFlag(FileAttributes.Directory)) pending.Push(entry);
            }
        }
        Paths.DirectoryAt("profile-delete");
        var staged = Paths.At("profile-delete", $"{id:N}-{Guid.NewGuid():N}");
        using (var db = Open())
            db.Execute("UPDATE seats SET json=? WHERE id=?", Pack(seat with { Authentication = null }), Id(id));
        Directory.Move(source, staged);
        Paths.SeatDirectory(id);
        WriteSeatManifest(seat);
        try { Directory.Delete(staged, recursive: true); }
        catch (IOException) { throw new InputException("Some files remain in the private profile-delete folder. Close provider applications and check the folder."); }
        catch (UnauthorizedAccessException) { throw new InputException("Windows blocked part of the deletion. Check the private profile-delete folder."); }
        Audit("profile-deleted");
        return 0;
    });

    public void SaveSession(Session session)
    {
        using var db = Open();
        var active = FleetState.IsActive(session);
        db.Execute("""
            INSERT INTO sessions(id,seat,active,started,json) VALUES(?,?,?,?,?)
            ON CONFLICT(id) DO UPDATE SET active=excluded.active,json=excluded.json
            """, Id(session.Id), Id(session.SeatId), active ? "1" : "0", session.Started.ToUniversalTime().ToString("O"), Pack(session));
    }

    public void SaveQuota(QuotaBucket quota)
    {
        Rules.ValidateQuota(quota);
        using var db = Open();
        SaveQuota(db, quota);
    }

    public bool SaveObservations(Guid seatId, Guid accountId, SeatAuthentication observed,
        Account? updated = null, IReadOnlyList<QuotaBucket>? quotas = null)
        => Paths.Locked(() => SaveObservationsLocked(seatId, accountId, observed, updated, quotas));

    private bool SaveObservationsLocked(Guid seatId, Guid accountId, SeatAuthentication observed,
        Account? updated, IReadOnlyList<QuotaBucket>? quotas)
    {
        using var db = Open();
        return db.Transaction(() =>
        {
            var seat = Read<Seat>(db, "SELECT json FROM seats WHERE id=?", Id(seatId)).SingleOrDefault();
            if (seat?.AccountId != accountId || seat.Authentication?.Observed > observed.Observed)
                return false;
            if (updated is not null && updated.Id == accountId)
            {
                var prior = Read<Account>(db, "SELECT json FROM accounts WHERE id=?", Id(accountId)).Single();
                if (prior.Observed > observed.Observed) return false;
                if (prior.State == AccountState.Authenticated && !Rules.SameIdentity(prior, updated) &&
                    (prior.Subject is not null || prior.Email is not null))
                {
                    db.Execute("UPDATE seats SET json=? WHERE id=?", Pack(seat with
                    {
                        Authentication = observed with { State = AccountState.Unverified, IdentityMismatch = true }
                    }), Id(seatId));
                    return false;
                }
                SaveAccount(db, updated with { DisplayName = prior.DisplayName, Subject = updated.Subject ?? prior.Subject });
            }
            db.Execute("UPDATE seats SET json=? WHERE id=?", Pack(seat with { Authentication = observed }), Id(seatId));
            if (quotas is null) return true;
            db.Execute("DELETE FROM quotas WHERE account=? AND source=?", Id(accountId), QuotaSource.Official.ToString());
            foreach (var quota in quotas)
            {
                Rules.ValidateQuota(quota);
                if (quota.AccountId != accountId || quota.Source != QuotaSource.Official)
                    throw new InputException("Unexpected quota observation key.");
                SaveQuota(db, quota);
            }
            return true;
        });
    }

    private static void SaveAccount(Sqlite db, Account account)
    {
        Rules.Text(account.DisplayName, 100);
        if (account.Provider.Length == 0 || !Rules.Identifier(account.Provider)) throw new InputException("Invalid account provider.");
        db.Execute("""
            INSERT INTO accounts(id,provider,json) VALUES(?,?,?)
            ON CONFLICT(id) DO UPDATE SET json=excluded.json WHERE accounts.provider=excluded.provider
            """, Id(account.Id), account.Provider, Pack(account));
    }

    private static void SaveQuota(Sqlite db, QuotaBucket quota) => db.Execute("""
        INSERT INTO quotas(id,account,source,json) VALUES(?,?,?,?)
        ON CONFLICT(id) DO UPDATE SET json=excluded.json WHERE quotas.account=excluded.account AND quotas.source=excluded.source
        """, Id(quota.Id), Id(quota.AccountId), quota.Source.ToString(), Pack(quota));

    public Settings LoadSettings()
    {
        var file = Paths.At("settings.json");
        return File.Exists(file) ? RuntimePaths.ReadJson<Settings>(file, 4096) : new();
    }

    public void SaveSettings(Settings value) => RuntimePaths.WriteJson(Paths.At("settings.json"), value);

    public void Audit(string code)
    {
        if (!Rules.Identifier(code)) throw new ArgumentOutOfRangeException(nameof(code));
        try
        {
            Paths.Locked(() =>
            {
                Paths.DirectoryAt("logs");
                var file = Paths.At("logs", "events.log");
                if (File.Exists(file) && new FileInfo(file).Length >= 131072)
                    File.Move(file, Paths.At("logs", "events.previous.log"), true);
                File.AppendAllText(file, $"{DateTimeOffset.UtcNow:O} {code}{Environment.NewLine}");
                return 0;
            });
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (InputException) { }
    }
}
