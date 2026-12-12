using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Morphflex.Core;
using Morphflex.Platform;

internal static class Program
{
    private static string FixturePath(string name) => Path.GetFullPath(Path.Combine(
        Environment.GetEnvironmentVariable("MORPHFLEX_TEST_ROOT") ?? (Directory.Exists(@"D:\Morphflex_Data")
            ? @"D:\Morphflex_Data\development-cache\fixtures" : Path.Combine(Path.GetTempPath(), "Morphflex-fixtures")), name));

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--inspect-dashboard-identity", var processId, var windowHandle] &&
            int.TryParse(processId, out int pid) && long.TryParse(windowHandle, out long hwnd))
        {
            using var process = Process.GetProcessById(pid);
            if (process.ProcessName != "Morphflex" || process.MainWindowHandle != new IntPtr(hwnd)) return 2;
            var target = new TrayActivationTarget("available", windowHandle, pid, process.StartTime.ToFileTimeUtc().ToString());
            Console.WriteLine(Shortcuts.ReadWindowAppId(target));
            return 0;
        }
        if (args is ["--hold", var fixture, var literal])
        {
            RuntimePaths.Atomic(Path.Combine(fixture, "received.txt"), Encoding.UTF8.GetBytes(literal + "|" +
                (Environment.GetEnvironmentVariable("OPENAI_API_KEY") is null ? "isolated" : "leaked")), overwrite: false);
            var timer = Stopwatch.StartNew();
            while (!File.Exists(Path.Combine(fixture, "exit")) && timer.Elapsed < TimeSpan.FromSeconds(30)) Thread.Sleep(40);
            return 0;
        }
        if (args is ["-c", "cli_auth_credentials_store=\"file\""] &&
            Environment.GetEnvironmentVariable("CODEX_HOME") is { } cliHome)
        {
            var auth = Path.Combine(cliHome, "fixture-auth.txt");
            var state = Directory.GetCurrentDirectory();
            if (File.Exists(auth)) state += "|" + File.ReadAllText(auth);
            RuntimePaths.Atomic(Path.Combine(cliHome, "fixture-state.txt"),
                Encoding.UTF8.GetBytes(state), overwrite: false);
            if (File.Exists(auth))
            {
                var clock = Stopwatch.StartNew();
                while (!File.Exists(Path.Combine(cliHome, "fixture-exit")) && clock.Elapsed < TimeSpan.FromSeconds(75))
                    Thread.Sleep(50);
            }
            return 0;
        }
        if (args is ["-c", "cli_auth_credentials_store=\"file\"", "login", "--device-auth"] &&
            Environment.GetEnvironmentVariable("CODEX_HOME") is { } loginHome)
        {
            RuntimePaths.Atomic(Path.Combine(loginHome, "fixture-login.txt"), "device-code fixture"u8, overwrite: false);
            return 0;
        }
        if (args is ["-c", "cli_auth_credentials_store=\"file\"", "app-server"] &&
            Environment.GetEnvironmentVariable("CODEX_HOME") is { } quotaHome)
            return RunQuotaFixture(quotaHome);
        if (args is ["-c", "cli_auth_credentials_store=\"file\"", "resume"] &&
            Environment.GetEnvironmentVariable("CODEX_HOME") is { } resumeHome)
        {
            RuntimePaths.Atomic(Path.Combine(resumeHome, "fixture-resume.txt"),
                Encoding.UTF8.GetBytes(Directory.GetCurrentDirectory()), overwrite: false);
            return 0;
        }
        if (args is ["--seed-ui", var uiRoot])
        {
            var uiStore = new RegistryStore(new RuntimePaths(uiRoot));
            for (int i = 0; i < 100; i++)
                uiStore.SaveSeat(Seat($"UI{i:000}", "codex-cli"));
            uiStore.SaveSettings(new("vi"));
            return 0;
        }
        if (args is ["--seed-visual", var visualRoot, var language, var population] &&
            language is "en" or "vi" && population is "empty" or "populated")
        {
            SeedVisualFixture(visualRoot, language, population == "populated");
            return 0;
        }
        if (args is ["--hold-visual", var exitFile])
        {
            SpinWait.SpinUntil(() => File.Exists(exitFile), TimeSpan.FromMinutes(4));
            return 0;
        }
        if (args is ["--seed-taskbar", var taskbarRoot])
        {
            var fixtureStore = new RegistryStore(new RuntimePaths(taskbarRoot));
            var one = Seat("taskbar-one", "custom-web") with { Url = "https://morphflex-taskbar-one.invalid/" };
            var two = Seat("taskbar-two", "custom-web") with { Url = "https://morphflex-taskbar-two.invalid/" };
            fixtureStore.SaveSeat(one);
            fixtureStore.SaveSeat(two);
            Console.WriteLine(JsonSerializer.Serialize(new[] { one.Id, two.Id }));
            return 0;
        }
        if (args is ["--seed-mode-ui", var modesRoot, var modesLanguage] && modesLanguage is "en" or "vi")
        {
            var local = new RegistryStore(new RuntimePaths(modesRoot));
            local.SaveSettings(new(modesLanguage));
            local.SaveSeat(Seat("Codex-Desktop", "codex-desktop") with { Provider = "openai" });
            local.SaveSeat(Seat("Antigravity", "antigravity") with { Provider = "google" });
            return 0;
        }
        if (args is ["--vscode-fixture", var vscodeRoot, var vscodeLauncher])
            return RunVsCodeFixture(vscodeRoot, vscodeLauncher);
        if (args is ["--inspect-taskbar", var inspectRoot, var inspectSeat] && Guid.TryParse(inspectSeat, out var seatId))
        {
            var fixtureStore = new RegistryStore(new RuntimePaths(inspectRoot));
            var fixtureSessions = new SessionService(fixtureStore, new Adapters(fixtureStore.Paths));
            if (fixtureStore.Active(seatId) is not { } session) return 2;
            var target = fixtureSessions.FindActivationTarget(seatId, session.Id);
            Console.WriteLine(JsonSerializer.Serialize(new { target, appId = Shortcuts.ReadWindowAppId(target) }));
            return 0;
        }
        if (args is ["--stop-taskbar-fixtures", var taskbarCleanup])
        {
            var rootPath = RuntimePaths.Absolute(taskbarCleanup);
            var fixtureParent = FixturePath("native-experience-fixtures") + Path.DirectorySeparatorChar;
            if (!rootPath.StartsWith(fixtureParent, StringComparison.OrdinalIgnoreCase)) return 2;
            var fixtureStore = new RegistryStore(new RuntimePaths(rootPath));
            foreach (var session in fixtureStore.Active())
            {
                var seat = fixtureStore.Seat(session.SeatId);
                if (seat is { Alias: "taskbar-one" or "taskbar-two", Adapter: "custom-web",
                    Url: "https://morphflex-taskbar-one.invalid/" or "https://morphflex-taskbar-two.invalid/" })
                    StopFixture(fixtureStore, session);
            }
            return 0;
        }
        if (args is ["--cleanup-browser", var browserRoot])
        {
            var tools = FixturePath("release-smoke");
            foreach (var path in Directory.EnumerateDirectories(Path.GetFullPath(browserRoot)))
            {
                if (!path.StartsWith(tools + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    !Guid.TryParseExact(Path.GetFileName(path), "N", out _) ||
                    !File.Exists(Path.Combine(path, "data", "morphflex.db"))) continue;
                var fixtureStore = new RegistryStore(new RuntimePaths(path));
                foreach (var session in fixtureStore.Active())
                {
                    var seat = fixtureStore.Seat(session.SeatId);
                    if (seat?.Alias is "system-a" or "system-b" &&
                        seat.Url is "https://morphflex-fixture-a.invalid/" or "https://morphflex-fixture-b.invalid/")
                        StopFixture(fixtureStore, session);
                }
            }
            return 0;
        }

        var rootParent = args.Length != 0 ? Path.GetFullPath(args[0]) : FixturePath("core");
        Directory.CreateDirectory(rootParent);
        var paths = new RuntimePaths(Path.Combine(rootParent, Guid.NewGuid().ToString("N")));
        var store = new RegistryStore(paths);
        var adapters = new Adapters(paths);
        var sessions = new SessionService(store, adapters);
        var metadata = new ProfileMetadataBackup(store);
        int pass = 0, fail = 0;
        var timerRun = Stopwatch.StartNew();

        Test("path validation", () =>
        {
            Throws(() => RuntimePaths.Absolute(@"C:\root\..\outside"));
            Throws(() => RuntimePaths.Absolute(@"\\server\share"));
            Throws(() => RuntimePaths.Absolute(@"C:\root\entry:stream"));
            Throws(() => paths.At("..", "other"));
            Throws(() => Rules.Https("https://name:pass@example.com"));
            Throws(() => Rules.Https("file:///etc/passwd"));
            Check(Rules.Https("https://example.com/a").Host == "example.com");
        });
        Test("account identifiers and manual emails", () =>
        {
            var first = Account("first") with { Email = "fixture@example.invalid", Subject = "opaque-id", State = AccountState.Authenticated };
            Check(Rules.SameIdentity(first, first with { Id = Guid.NewGuid(), Email = "other@example.invalid" }));
            Check(!Rules.SameIdentity(first, first with { Subject = "separate-id" }));
            Check(!Rules.SameIdentity(first with { Subject = null }, first with { Subject = null, State = AccountState.Unverified }));
            Check(Rules.SameIdentity(first with { Subject = null }, first with { Subject = null, Email = "FIXTURE@example.invalid" }));
        });
        Test("standalone account links to a seat and removal preserves profile files", () =>
        {
            var account = Account("Standalone fixture") with { Subscription = "Business" };
            store.CreateAccount(account);
            Throws(() => store.CreateAccount(account));
            var seat = Seat("Account-Link", "codex-cli") with { AccountId = account.Id };
            store.SaveSeat(seat);
            var home = paths.SeatDirectory(seat.Id, "home");
            var marker = Path.Combine(home, "fixture-state.txt");
            File.WriteAllText(marker, "isolated state");
            store.RemoveSeat(seat.Id);
            Check(store.Seat(seat.Id) is null && File.ReadAllText(marker) == "isolated state");
            Check(store.Catalog().Accounts.Single(x => x.Id == account.Id).Subscription == "Business");
        });
        Test("seat appearance preserves immutable profile and rejects unsafe icon metadata", () =>
        {
            var seat = Seat("appearance", "codex-cli");
            store.SaveSeat(seat);
            var config = paths.SeatDirectory(seat.Id, "home");
            File.WriteAllText(Path.Combine(config, "fixture.txt"), "isolated test data");
            var accent = new SeatAppearance(true, "#F97316", "#12151B");
            Check(store.UpdateAppearance(seat.Id, "renamed-seat", "QA", "#43AC77", accent).Id == seat.Id);
            var reopened = new RegistryStore(paths).Seat(seat.Id);
            Check(reopened is { Alias: "renamed-seat", Badge: "QA" } && reopened.Appearance == accent);
            Check(File.Exists(Path.Combine(config, "fixture.txt")));
            Throws(() => store.UpdateAppearance(seat.Id, "renamed-seat", "QA", "#43AC77", accent with { IconKey = "..\\unsafe" }));
            Check(store.UpdateAppearance(seat.Id, "renamed-seat", "QA", "#43AC77", null).Appearance is null);
        });
        Test("quota semantics and app-server parsing", () =>
        {
            var account = Account("Quota fixture");
            var now = DateTimeOffset.UtcNow;
            using var reply = JsonDocument.Parse("""{"rateLimitsByLimitId":{"codex":{"limitName":"Codex","primary":{"usedPercent":32,"windowDurationMins":300,"resetsAt":2020000000},"secondary":{"windowDurationMins":10080}}}}""");
            var quotas = QuotaService.ParseQuotas(account.Id, reply.RootElement, now);
            Check(quotas.Count == 2 && quotas[0].Remaining == 68 && quotas[1].Used is null);
            Check(quotas[0].UntilReset(now) > TimeSpan.Zero && quotas[0].IsStale(now.AddHours(1)));
            Check(quotas[1].UntilReset(now) is null && quotas[1].Source == QuotaSource.Official);
            Throws(() => Rules.ValidateQuota(quotas[0] with { Used = 145 }));
            Check(CodexBrowserLogin.TryOfficialUrl("https://auth.openai.com/authorize?fixture=yes", out _));
            Check(!CodexBrowserLogin.TryOfficialUrl("https://auth.openai.com.example.invalid/", out _));
            Check(!CodexBrowserLogin.TryOfficialUrl("https://auth.openai.com:9443/", out _));
            Check(!CodexBrowserLogin.TryOfficialUrl("https://name@auth.openai.com/", out _));
        });
        Test("seat-specific auth evidence and shared account quota", () =>
        {
            var account = Account("Shared fixture");
            var one = Seat("auth1", "codex-cli") with { AccountId = account.Id };
            var two = Seat("auth2", "codex-cli") with { AccountId = account.Id };
            store.SaveSeat(one, account);
            store.SaveSeat(two);
            var now = DateTimeOffset.UtcNow;
            var verified = account with
            {
                Subject = "fixture-subject", State = AccountState.Authenticated, Observed = now, Email = "shared@example.invalid"
            };
            Check(store.SaveObservations(one.Id, account.Id, new(AccountState.Authenticated, now, "fixture"), verified,
                [new(Guid.NewGuid(), account.Id, "fixture", "test", 30, null, now, QuotaSource.Official)]));
            Check(store.SaveObservations(two.Id, account.Id, new(AccountState.SignedOut, now, "fixture")));
            Check(store.Seat(one.Id)?.Authentication?.State == AccountState.Authenticated);
            Check(store.Seat(two.Id)?.Authentication?.State == AccountState.SignedOut);
            Check(store.Catalog().Quotas.Any(x => x.AccountId == account.Id && x.Source == QuotaSource.Official));
            Check(!store.SaveObservations(two.Id, account.Id, new(AccountState.Authenticated, now, "fixture"),
                verified with { Subject = "some-other-id" }));
            Check(store.Seat(two.Id)?.Authentication?.IdentityMismatch == true);
        });
        Test("provider extension validation", () =>
        {
            var file = paths.At("fixture.json");
            RuntimePaths.WriteJson(file, new ExtensionManifest("../unsafe", "Fixture", "https://example.com"));
            Throws(() => adapters.ImportExtension(file));
            RuntimePaths.WriteJson(file, new ExtensionManifest("ext-example", "Example", "https://example.com"));
            Check(adapters.ImportExtension(file).Id == "ext-example");
            Check(adapters.Get("ext-example").Capabilities.HasFlag(Capability.Web));
        });
        Test("seat persistence, collision and referential integrity", () =>
        {
            var account = Account("main fixture");
            var seat = Seat("persist", "codex-cli") with { AccountId = account.Id };
            store.SaveSeat(seat, account);
            Check(new RegistryStore(paths).Seat(seat.Id)?.Alias == seat.Alias);
            Throws(() => store.SaveSeat(seat with { Id = Guid.NewGuid(), Alias = "PERSIST" }));
            Throws(() => store.SaveSeat(Seat("bogus", "codex-cli") with { AccountId = Guid.NewGuid() }));
            store.RemoveSeat(seat.Id);
            Check(store.Seat(seat.Id) is null && Directory.Exists(paths.SeatDirectory(seat.Id)));
        });
        Test("parallel registry operations and 100 seats", () =>
        {
            var sw = Stopwatch.StartNew();
            Parallel.For(0, 100, new ParallelOptions { MaxDegreeOfParallelism = 4 },
                i => store.SaveSeat(Seat($"F{i:000}", "codex-cli")));
            var writeTime = sw.ElapsedMilliseconds;
            sw.Restart();
            Check(store.Catalog().Seats.Count(x => x.Alias.StartsWith('F')) == 100);
            Console.WriteLine($"100 seats: create {writeTime} ms, catalog read {sw.ElapsedMilliseconds} ms");
        });
        Test("tray snapshot preserves privacy, unknown and stale quota across 100 seats", () =>
        {
            var fleet = new TrayFleetService(store, adapters);
            var prior = fleet.Snapshot();
            var account = Account("Fixture Display") with
            {
                Email = "tray-fixture@example.invalid", Subject = "fixture-subject",
                Subscription = "Fixture Plus", Notes = "fixture-private-notes"
            };
            var seat = Seat("tray-masked", "codex-cli") with { AccountId = account.Id };
            store.SaveSeat(seat, account);
            var now = DateTimeOffset.UtcNow;
            store.SaveQuota(new(Guid.NewGuid(), account.Id, "Fixture", "Expired", 98, now.AddMinutes(-2),
                now.AddMinutes(-10), QuotaSource.Manual));
            store.SaveQuota(new(Guid.NewGuid(), account.Id, "Fixture", "Unknown", null, null, now, QuotaSource.Manual));
            var snapshot = fleet.Snapshot(includeResources: true);
            var row = snapshot.Seats.Single(x => x.SeatId == seat.Id);
            Check(snapshot.Seats.Count(x => x.Alias.StartsWith('F')) == 100);
            Check(row.DisplayName == seat.Alias && row.State == TraySeatState.Standby);
            Check(row.Quota.Any(x => x is { Window: "Expired", Stale: true, Remaining: 2 }));
            Check(row.Quota.Any(x => x is { Window: "Unknown", Remaining: null, ResetAt: null }));
            Check(snapshot.LowQuotaSeats == prior.LowQuotaSeats && snapshot.Resources is { ManagedWorkingSetBytes: 0, Complete: true });
            fleet.UpdatePreferences(new(false, TrayCloseBehavior.Ask, null));
            var reopened = new TrayFleetService(new RegistryStore(paths), new Adapters(paths)).Snapshot();
            Check(reopened.Preferences is { PrivacyMode: false, CloseBehavior: TrayCloseBehavior.Ask, StartAtSignIn: false });
            Check(reopened.Seats.Single(x => x.SeatId == seat.Id).DisplayName == "Fixture Display");
            var json = JsonSerializer.Serialize(reopened);
            Check(!json.Contains(account.Email!) && !json.Contains(account.Subject!) &&
                  !json.Contains(account.Notes!) && !json.Contains(account.Id.ToString()));
            store.SaveQuota(new(Guid.NewGuid(), account.Id, "Fixture", "Fresh", 85, now.AddHours(1), now, QuotaSource.Manual));
            var fresh = fleet.Snapshot();
            Check(fresh.KnownQuotaSeats == prior.KnownQuotaSeats + 1 && fresh.LowQuotaSeats == (prior.LowQuotaSeats ?? 0) + 1);
            fleet.UpdatePreferences(new(prior.Preferences.PrivacyMode, prior.Preferences.CloseBehavior, prior.Preferences.StartAtSignIn));
        });
        Test("tray wire rejects duplicate fields and unbounded frames", () =>
        {
            using var output = new MemoryStream();
            var request = new TrayRequest(1, "snapshot", true, null, null);
            TrayWire.WriteAsync(output, request, TrayWire.RequestLimit).GetAwaiter().GetResult();
            using var input = new FragmentedStream(output.ToArray());
            Check(TrayWire.ReadAsync<TrayRequest>(input, TrayWire.RequestLimit).GetAwaiter().GetResult() == request);
            using var oversized = new MemoryStream(BitConverter.GetBytes(TrayWire.RequestLimit + 1));
            InvalidFrame(() => TrayWire.ReadAsync<TrayRequest>(oversized, TrayWire.RequestLimit).GetAwaiter().GetResult());
            using var duplicate = Frame("""{"version":1,"operation":"snapshot","operation":"refresh"}""");
            InvalidFrame(() => TrayWire.ReadAsync<TrayRequest>(duplicate, TrayWire.RequestLimit).GetAwaiter().GetResult());
            using var truncated = new MemoryStream(output.ToArray()[..^3]);
            InvalidFrame(() => TrayWire.ReadAsync<TrayRequest>(truncated, TrayWire.RequestLimit).GetAwaiter().GetResult());
            using var small = new MemoryStream();
            InvalidFrame(() => TrayWire.WriteAsync(small, request, 10).GetAwaiter().GetResult());
            Check(small.Length == 0);
        });
        Test("operating mode defaults, Alpha.4 migration and sign-in opt-in", () =>
        {
            var scoped = new RuntimePaths(paths.DirectoryAt("mode-fixture"));
            var local = new RegistryStore(scoped);
            var service = new TrayFleetService(local, new Adapters(scoped));
            Check(service.LoadPreferences() is { Mode: OperatingMode.LauncherOnly, StartAtSignIn: false });
            RuntimePaths.WriteJson(scoped.At("tray-preferences.json"), new { privacyMode = false, closeBehavior = TrayCloseBehavior.Ask, startAtSignIn = true });
            Check(service.LoadPreferences() is { Mode: OperatingMode.LightweightTray, CloseBehavior: TrayCloseBehavior.Ask,
                PrivacyMode: false, StartAtSignIn: true });
            service.UpdatePreferences(new(null, null, null, OperatingMode.DashboardOnly));
            var reopened = new TrayFleetService(new RegistryStore(scoped), new Adapters(scoped));
            Check(reopened.LoadPreferences() is { Mode: OperatingMode.DashboardOnly, CloseBehavior: TrayCloseBehavior.Ask,
                PrivacyMode: false, StartAtSignIn: false });
            Check(reopened.UpdatePreferences(new(null, null, null, OperatingMode.LightweightTray)).StartAtSignIn == false);
            Check(reopened.UpdatePreferences(new(null, null, true)).StartAtSignIn);
        });
        Test("canonical fleet distinguishes unavailable, authentication, failed and unknown", () =>
        {
            var scoped = new RuntimePaths(paths.DirectoryAt("fleet-state-fixture"));
            var local = new RegistryStore(scoped);
            var definitions = new Adapters(scoped);
            var unavailable = Seat("sample-desktop", "codex-desktop");
            var signedOut = Seat("sample-signedout", "codex-cli");
            var failure = Seat("sample-failed", "codex-cli");
            var ready = Seat("sample-ready", "codex-cli");
            foreach (var seat in new[] { unavailable, failure, ready }) local.SaveSeat(seat);
            var authFile = new SeatAuthentication(AccountState.SignedOut, DateTimeOffset.UtcNow, "synthetic-observation");
            var login = Account("signed out fixture");
            local.SaveSeat(signedOut with { AccountId = login.Id }, login);
            Check(local.SaveObservations(signedOut.Id, login.Id, authFile));
            var id = Guid.NewGuid();
            var failed = new Session(id, failure.Id, failure.Adapter, scoped.Root, SessionState.Failed, scoped.JobName(id),
                Environment.ProcessPath!, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
            local.SaveSession(failed);
            var snapshot = new TrayFleetService(local, definitions).Snapshot();
            Check(snapshot is { RegisteredSeats: 4, RunningSeats: 0, StandbySeats: 1, OtherSeats: 3, ActiveSessions: 0 });
            Check(snapshot.Seats.Single(x => x.SeatId == unavailable.Id).State == TraySeatState.Unavailable);
            Check(snapshot.Seats.Single(x => x.SeatId == signedOut.Id).State == TraySeatState.AuthenticationRequired);
            Check(snapshot.Seats.Single(x => x.SeatId == failure.Id) is { State: TraySeatState.Failed, SessionId: null });
            Check(FleetState.Resolve(failure, failed with { State = SessionState.Unknown }, definitions.Get(failure.Adapter)) == TraySeatState.Unknown);
            Check(FleetState.Resolve(signedOut, failed with { State = SessionState.Running }, definitions.Get(signedOut.Adapter)) == TraySeatState.Running);
        });
        Test("quota refresh shares account locks and concurrency budget", () =>
        {
            var account = Account("Quota gate fixture");
            var seat = Seat("quota-gate", "codex-cli") with { AccountId = account.Id, Executable = paths.At("missing.exe") };
            store.SaveSeat(seat, account);
            paths.DirectoryAt("quota-locks");
            var accountFile = paths.At("quota-locks", $"{account.Id:N}.lock");
            using (var lease = File.Open(accountFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var fleet = new TrayFleetService(new RegistryStore(paths), adapters);
                Check(fleet.Snapshot().Seats.Single(x => x.SeatId == seat.Id).RefreshPending);
                Check(new QuotaService(store, adapters).RefreshAsync(seat, account).GetAwaiter().GetResult() == "refresh-busy");
            }
            using var first = File.Open(paths.At("quota-locks", "slot-0.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            using var second = File.Open(paths.At("quota-locks", "slot-1.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            using var timeout = new CancellationTokenSource(200);
            bool cancelled = false;
            try { new QuotaService(store, adapters).RefreshAsync(seat, account, timeout.Token).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled);
            Check(!new TrayFleetService(store, adapters).Snapshot().Seats.Single(x => x.SeatId == seat.Id).RefreshPending);
        });
        Test("profile deletion keeps the registry and neighboring profile", () =>
        {
            var target = Seat("delete-fixture", "codex-cli");
            var neighbor = Seat("delete-neighbor", "codex-cli");
            store.SaveSeat(target);
            store.SaveSeat(neighbor);
            var protectedFile = Path.Combine(paths.SeatDirectory(neighbor.Id, "home"), "fixture.txt");
            File.WriteAllText(protectedFile, "keep");
            var file = Path.Combine(paths.SeatDirectory(target.Id, "home"), "fixture.txt");
            File.WriteAllText(file, "remove");
            store.DeleteProfile(target.Id);
            Check(store.Seat(target.Id) is not null && File.Exists(protectedFile) && !File.Exists(file));
            Check(File.Exists(paths.At("seats", target.Id.ToString("N"), "seat.json")));
        });
        Test("browser and CLI arguments and isolation", () =>
        {
            var browserExe = paths.At("brave.exe");
            File.Copy(Environment.ProcessPath!, browserExe);
            var one = Seat("browser1", "chatgpt-web") with { Executable = browserExe };
            var two = Seat("browser2", "chatgpt-web") with { Executable = browserExe };
            var legacyProfile = paths.SeatDirectory(one.Id, "browser");
            var a = adapters.Plan(one);
            var b = adapters.Plan(two);
            Check(a.Arguments[0].StartsWith("--user-data-dir=") && b.Arguments[0].StartsWith("--user-data-dir="));
            Check(a.Arguments[0] != b.Arguments[0] && a.Arguments.All(x => !x.Contains("no-sandbox")));
            Check(a.Arguments.Contains($"--user-data-dir={legacyProfile}"));
            Check(Path.GetFileName(paths.BrowserDirectory(two.Id)) == $"mf-{two.Id:N}");
            var codexExe = paths.At("codex.exe");
            File.Copy(Environment.ProcessPath!, codexExe);
            var cli = adapters.Plan(Seat("fixture-cli", "codex-cli") with { Executable = codexExe });
            Check(cli.Environment["CODEX_HOME"].Contains("seats"));
            Check(cli.NewConsole && !cli.Environment.ContainsKey("OPENAI_API_KEY"));
            foreach (var (adapter, filename, profileVariable) in new[]
            {
                ("claude-cli", "claude.exe", "CLAUDE_CONFIG_DIR"), ("gemini-cli", "gemini.exe", "GEMINI_CLI_HOME"),
                ("vscode", "Code.exe", "")
            })
            {
                var installed = Path.Combine(paths.DirectoryAt("fixture-programs", adapter), filename);
                File.Copy(Environment.ProcessPath!, installed);
                var sampleA = Seat(adapter + "-a", adapter) with { Provider = adapters.Get(adapter).Provider, Executable = installed };
                var sampleB = sampleA with { Id = Guid.NewGuid(), Alias = adapter + "-b" };
                var planA = adapters.Plan(sampleA);
                var planB = adapters.Plan(sampleB);
                Check(planA.WorkingDirectory != planB.WorkingDirectory);
                if (profileVariable.Length > 0)
                    Check(planA.Environment[profileVariable] != planB.Environment[profileVariable] && planA.NewConsole);
                else
                {
                    Check(planA.Arguments[1] != planB.Arguments[1] && planA.Arguments[3] != planB.Arguments[3] && !planA.NewConsole);
                    Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(installed)!, "data"));
                    Throws(() => adapters.Plan(sampleA));
                }
            }
            Throws(() => adapters.Plan(one with { Arguments = ["--no-sandbox"] }));
        });
        Test("bounded import and non-secret metadata backup", () =>
        {
            var file = paths.At("metadata.json");
            metadata.ExportMetadata(file);
            var json = File.ReadAllText(file);
            Check(!json.Contains("fixture@example.invalid") && !json.Contains("workingDirectory") && !json.Contains("accountId"));
            var blocked = paths.At("unsupported.json");
            File.WriteAllText(blocked, """{"schema":99,"seats":[]}""");
            Throws(() => metadata.ImportMetadata(blocked, adapters));
        });
        Test("redacted event codes", () =>
        {
            store.Audit("fixture-approved");
            bool blocked = false;
            try { store.Audit("Bearer fixture-dummy-secret"); }
            catch (ArgumentOutOfRangeException) { blocked = true; }
            Check(blocked && !File.ReadAllText(paths.At("logs", "events.log")).Contains("fixture-dummy-secret"));
        });
        Test("explicit authorization failures are distinguished from quota errors", () =>
        {
            using var unauthorized = JsonDocument.Parse("""{"code":-32603,"data":{"status":401}}""");
            using var offline = JsonDocument.Parse("""{"code":-32603,"message":"fixture offline"}""");
            Check(QuotaService.RequiresReauthentication(unauthorized.RootElement));
            Check(!QuotaService.RequiresReauthentication(offline.RootElement));
        });
        Test("owned-process lifecycle, detached store and no force-stop", () =>
        {
            var fixture = paths.DirectoryAt("process");
            var gate = Path.Combine(fixture, "exit");
            const string literal = "value with spaces & \"quoted\" trailing\\";
            var seat = Seat("owned", "custom-desktop") with
            {
                Executable = Environment.ProcessPath, Arguments = ["--hold", fixture, literal]
            };
            store.SaveSeat(seat);
            var previous = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", "fixture-not-a-real-key");
            try
            {
                var session = sessions.Launch(seat.Id);
                Check(session.RootPid is > 0 && session.CreationFileTime is > 0);
                Check(SpinWait.SpinUntil(() => File.Exists(Path.Combine(fixture, "received.txt")), 5000));
                Check(File.ReadAllText(Path.Combine(fixture, "received.txt")) == literal + "|isolated");
                var reopened = new SessionService(new RegistryStore(paths), new Adapters(paths));
                reopened.Recover();
                Check(reopened.Launch(seat.Id).Id == session.Id);
                Check(reopened.Resource(session) is { ProcessCount: 1 });
                var fleet = new TrayFleetService(store, adapters);
                var preview = fleet.PreviewHibernate().Sessions.Single(x => x.SeatId == seat.Id);
                Check(preview is { Activity: "unknown", SupportsGracefulClose: true } && preview.SessionId == session.Id);
                Check(fleet.Snapshot(includeResources: true).Resources is { MeasuredJobs: 1, ManagedWorkingSetBytes: > 0 });
                var stale = fleet.HibernateAsync([new(seat.Id, Guid.NewGuid())]).GetAwaiter().GetResult();
                Check(stale.Results.Single().Status == "session-changed" && reopened.Resource(session) is { ProcessCount: 1 });
                Check(fleet.ActivationTarget(new(seat.Id, Guid.NewGuid())).Status == "session-changed");
                Check(fleet.ActivationTarget(new(seat.Id, session.Id)).Status == "no-owned-window");
                Check(reopened.StopAsync(seat.Id, false).GetAwaiter().GetResult().Status == "activity-unknown");
                Check(reopened.StopAsync(seat.Id, true).GetAwaiter().GetResult().Status == "no-owned-window");
                File.WriteAllText(gate, "done");
                Check(SpinWait.SpinUntil(() =>
                {
                    reopened.Recover();
                    return store.Active(seat.Id) is null;
                }, 5000));
            }
            finally
            {
                Environment.SetEnvironmentVariable("OPENAI_API_KEY", previous);
                if (!File.Exists(gate)) File.WriteAllText(gate, "done");
            }
        });
        Test("shortcut uses MORPHFLEX launcher target", () =>
        {
            var seat = Seat("with-link", "codex-cli");
            store.SaveSeat(seat);
            var icon = paths.At("tiny.ico");
            File.WriteAllBytes(icon, [0, 0, 1, 0, 0, 0]);
            var file = Shortcuts.Create(paths, seat, Environment.ProcessPath!, icon);
            Check(File.Exists(file) && new FileInfo(file).Length > 100);
        });
        if (args is [_, "--tray-bridge", var bridge])
        {
            Test("tray bridge validates frames and returns versioned snapshots over process pipes", () =>
            {
                var unusedRoot = paths.At("must-not-create");
                Check(ProvokeBridge(bridge, unusedRoot, """{"version":8,"operation":"snapshot"}""").Error == "unsupported-version");
                Check(ProvokeBridge(bridge, unusedRoot, """{"version":1,"operation":"hibernate","reviewed":[]}""").Error == "bad-request");
                Check(ProvokeBridge(bridge, unusedRoot, """{"version":1,"operation":"snapshot","unexpected":true}""").Error == "bad-frame");
                Check(!Directory.Exists(unusedRoot));
                var times = new List<long>();
                for (int i = 0; i < 8; i++)
                {
                    var timer = Stopwatch.StartNew();
                    var result = ProvokeBridge(bridge, paths.Root, """{"version":1,"operation":"snapshot","includeResources":true}""");
                    times.Add(timer.ElapsedMilliseconds);
                    Check(result is { Version: 1, Ok: true, Result: JsonElement });
                    var data = (JsonElement)result.Result!;
                    Check(data.GetProperty("registeredSeats").GetInt32() >= 100);
                    Check(data.GetProperty("resources").GetProperty("bridgeWorkingSetBytes").GetInt64() > 0);
                    var json = data.GetRawText();
                    Check(!json.Contains("@example.invalid") && !json.Contains("fixture-private-notes"));
                }
                Console.WriteLine("Bridge snapshot including process launch, 100+ seats (ms): " + string.Join(", ", times));
                var setting = ProvokeBridge(bridge, paths.Root, """{"version":1,"operation":"setPreferences","preferences":{"closeBehavior":"tray"}}""");
                Check(setting.Ok && ((JsonElement)setting.Result!).GetProperty("closeBehavior").GetString() == "tray");
                var refresh = ProvokeBridge(bridge, paths.Root, """{"version":1,"operation":"refresh"}""");
                Check(refresh.Ok && ((JsonElement)refresh.Result!).GetProperty("results").GetArrayLength() == 0);
            });
        }
        if (args is [_, "--system", var launcher])
        {
            Test("explicit Codex refresh stores real fixture buckets and preserves stale observations", () =>
            {
                var binary = paths.DirectoryAt("quota-bin");
                foreach (var item in Directory.EnumerateFiles(AppContext.BaseDirectory))
                    File.Copy(item, Path.Combine(binary, Path.GetFileName(item)));
                var executable = Path.Combine(binary, "codex.exe");
                File.Copy(Environment.ProcessPath!, executable);
                var account = Account("Quota wire fixture") with { Subscription = "Business fixture" };
                var seat = Seat("quota-wire", "codex-cli") with { Executable = executable, AccountId = account.Id };
                store.SaveSeat(seat, account);
                var modeFile = Path.Combine(paths.SeatDirectory(seat.Id, "home"), "quota-mode.txt");
                var service = new QuotaService(store, adapters);

                File.WriteAllText(modeFile, "browser");
                using var loginTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var login = CodexBrowserLogin.OpenAsync(store, adapters, seat.Id, loginTimeout.Token).GetAwaiter().GetResult();
                try
                {
                    Check(login.Url.Host == "auth.openai.com");
                    Throws(() => new SessionService(store, adapters).Launch(seat.Id));
                    Check(login.WaitAsync(loginTimeout.Token).GetAwaiter().GetResult());
                }
                finally { login.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
                File.WriteAllText(modeFile, "browser-cancel");
                var cancel = CodexBrowserLogin.OpenAsync(store, adapters, seat.Id, loginTimeout.Token).GetAwaiter().GetResult();
                cancel.DisposeAsync().AsTask().GetAwaiter().GetResult();

                Check(Refresh("normal") == "quota-refreshed");
                var snapshot = store.Catalog();
                var identity = snapshot.Accounts.Single(x => x.Id == account.Id);
                Check(identity is { Email: "quota-wire@example.invalid", Subscription: "business", State: AccountState.Authenticated });
                var bucket = snapshot.Quotas.Single(x => x.AccountId == account.Id);
                Check(bucket is { Remaining: 63, Window: "75 min", Reset: not null });
                Check(!bucket.IsStale(DateTimeOffset.UtcNow, store.Seat(seat.Id)?.Authentication));

                Check(Refresh("empty") == "quota-unavailable");
                Check(store.Seat(seat.Id)?.Authentication?.State == AccountState.Authenticated);
                Check(bucket.IsStale(DateTimeOffset.UtcNow, store.Seat(seat.Id)?.Authentication));
                Check(Refresh("expired") == "reauthentication-required");
                Check(store.Seat(seat.Id)?.Authentication?.State == AccountState.ReauthenticationRequired);
                Check(Refresh("signed-out") == "provider-signed-out");
                Check(store.Seat(seat.Id)?.Authentication?.State == AccountState.SignedOut);
                Check(store.Catalog().Quotas.Single(x => x.AccountId == account.Id) == bucket);

                string Refresh(string mode)
                {
                    File.WriteAllText(modeFile, mode);
                    var linked = store.Catalog().Accounts.Single(x => x.Id == account.Id);
                    return service.RefreshAsync(store.Seat(seat.Id)!, linked).GetAwaiter().GetResult();
                }
            });
            Test("two Codex fixture seats keep separate auth state and projects across dashboard restart", () =>
            {
                var binary = paths.DirectoryAt("cli-bin");
                foreach (var item in Directory.EnumerateFiles(AppContext.BaseDirectory))
                    File.Copy(item, Path.Combine(binary, Path.GetFileName(item)));
                var executable = Path.Combine(binary, "codex.exe");
                File.Copy(Environment.ProcessPath!, executable);
                var one = Seat("cli-live-a", "codex-cli") with
                {
                    Executable = executable, WorkingDirectory = paths.DirectoryAt("project-a")
                };
                var two = Seat("cli-live-b", "codex-cli") with
                {
                    Executable = executable, WorkingDirectory = paths.DirectoryAt("project-b")
                };
                store.SaveSeat(one);
                store.SaveSeat(two);
                var home1 = paths.SeatDirectory(one.Id, "home");
                var home2 = paths.SeatDirectory(two.Id, "home");
                var control = Path.Combine(paths.DirectoryAt("personal-cli-fixture"), "fixture-auth.txt");
                File.WriteAllText(control, "personal fixture unchanged");
                File.WriteAllText(Path.Combine(home1, "fixture-auth.txt"), "fixture-a");
                File.WriteAllText(Path.Combine(home2, "fixture-auth.txt"), "fixture-b");
                var signIn = sessions.SignInCodex(one.Id, deviceCode: true);
                Check(SpinWait.SpinUntil(() => File.Exists(Path.Combine(home1, "fixture-login.txt")), 10000));
                Check(SpinWait.SpinUntil(() =>
                {
                    sessions.Recover();
                    return store.Active(one.Id) is null;
                }, 5000));
                Check(signIn.ProjectPath == home1 && !File.Exists(Path.Combine(home2, "fixture-login.txt")));
                try
                {
                    var first = LaunchFromPackage(one.Id);
                    var second = LaunchFromPackage(two.Id);
                    Check(first.RootPid != second.RootPid && first.ProjectPath != second.ProjectPath);
                    var state1 = Path.Combine(home1, "fixture-state.txt");
                    var state2 = Path.Combine(home2, "fixture-state.txt");
                    Check(SpinWait.SpinUntil(() => File.Exists(state1) && File.Exists(state2), 10000));
                    Check(File.ReadAllText(state1) == first.ProjectPath + "|fixture-a");
                    Check(File.ReadAllText(state2) == second.ProjectPath + "|fixture-b");
                    var dashboard = Path.Combine(Path.GetDirectoryName(launcher)!, "Morphflex.exe");
                    DashboardRoundTrip(dashboard, "daily-restart-one");
                    Check(sessions.Resource(first)?.ProcessCount > 0 && sessions.Resource(second)?.ProcessCount > 0);
                    Check(RootIsLive(first) && RootIsLive(second));
                    DashboardRoundTrip(dashboard, "daily-restart-two");
                    Check(store.Active(one.Id)?.Id == first.Id && store.Active(two.Id)?.Id == second.Id);
                    Check(sessions.StopReviewedAsync(one.Id, first.Id).GetAwaiter().GetResult().Status == "close-in-provider");
                    File.WriteAllText(Path.Combine(home1, "fixture-exit"), "done");
                    Check(SpinWait.SpinUntil(() =>
                    {
                        sessions.Recover();
                        return store.Active(one.Id) is null;
                    }, 5000));
                    Check(sessions.Resource(second)?.ProcessCount > 0 && RootIsLive(second) &&
                        File.ReadAllText(control) == "personal fixture unchanged");
                    var chosenProject = paths.DirectoryAt("chosen-project");
                    Throws(() => sessions.LaunchCodexProject(two.Id, chosenProject, resume: true));
                    var resumed = sessions.LaunchCodexProject(one.Id, chosenProject, resume: true);
                    var resumeMarker = Path.Combine(home1, "fixture-resume.txt");
                    Check(SpinWait.SpinUntil(() => File.Exists(resumeMarker), 5000));
                    Check(resumed.ProjectPath == chosenProject && File.ReadAllText(resumeMarker) == chosenProject);
                    Check(store.Seat(one.Id)?.WorkingDirectory == one.WorkingDirectory && !File.Exists(Path.Combine(home2, "fixture-resume.txt")));
                    Check(RootIsLive(second));
                }
                finally
                {
                    File.WriteAllText(Path.Combine(home1, "fixture-exit"), "done");
                    File.WriteAllText(Path.Combine(home2, "fixture-exit"), "done");
                    SpinWait.SpinUntil(() =>
                    {
                        sessions.Recover();
                        return store.Active(one.Id) is null && store.Active(two.Id) is null;
                    }, 5000);
                }

                Session LaunchFromPackage(Guid seatId)
                {
                    var info = new ProcessStartInfo(launcher) { UseShellExecute = false };
                    foreach (var argument in new[] { "launch", "--seat", seatId.ToString("D"), "--root", paths.Root })
                        info.ArgumentList.Add(argument);
                    using var process = Process.Start(info)!;
                    Check(process.WaitForExit(10000) && process.ExitCode == 0);
                    return store.Active(seatId) ?? throw new InvalidOperationException("Missing launched session.");
                }

                static bool RootIsLive(Session session)
                {
                    using var process = Process.GetProcessById(session.RootPid!.Value);
                    return !process.HasExited && process.StartTime.ToFileTimeUtc() == session.CreationFileTime;
                }

                void DashboardRoundTrip(string dashboard, string marker)
                {
                    var start = new ProcessStartInfo(dashboard) { UseShellExecute = false };
                    start.ArgumentList.Add("--root");
                    start.ArgumentList.Add(paths.Root);
                    start.Environment["MORPHFLEX_BENCHMARK_MARKER"] = marker;
                    using var process = Process.Start(start)!;
                    try
                    {
                        Check(SpinWait.SpinUntil(() => File.Exists(paths.At("benchmark", marker)) || process.HasExited, 10000));
                        Check(!process.HasExited);
                        IntPtr window = IntPtr.Zero;
                        Check(SpinWait.SpinUntil(() =>
                        {
                            window = FindDashboardWindow(process.Id, paths.RuntimeScope);
                            return window != IntPtr.Zero;
                        }, 5000));
                        Check(PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero));
                        Check(process.WaitForExit(8500));
                    }
                    finally
                    {
                        if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
                    }
                }
            });
            Test("two independent live Chromium profiles, shortcut and graceful ownership", () =>
            {
                var a = Seat("system-a", "custom-web") with { Url = "https://morphflex-fixture-a.invalid/" };
                var b = Seat("system-b", "custom-web") with { Url = "https://morphflex-fixture-b.invalid/" };
                store.SaveSeat(a);
                store.SaveSeat(b);
                var icon = Path.Combine(Path.GetDirectoryName(launcher)!, "assets", "Morphflex.ico");
                var shortcut = Shortcuts.Create(paths, a, launcher, icon);
                using var launch = Process.Start(new ProcessStartInfo(shortcut) { UseShellExecute = true });
                Check(SpinWait.SpinUntil(() => store.Active(a.Id)?.State == SessionState.Running, 15000));
                var aSession = store.Active(a.Id)!;
                Session? bSession = null;
                try
                {
                    bSession = sessions.Launch(b.Id);
                    Check(aSession.RootPid != bSession.RootPid);
                    Check(SpinWait.SpinUntil(() =>
                        File.Exists(Path.Combine(paths.BrowserDirectory(a.Id), "Local State")) &&
                        File.Exists(Path.Combine(paths.BrowserDirectory(b.Id), "Local State")), 12000));
                    Check(SpinWait.SpinUntil(() => sessions.Resource(aSession)?.ProcessCount > 1 &&
                        sessions.Resource(bSession)?.ProcessCount > 1, 8000));
                    Check(sessions.StopAsync(a.Id, false).GetAwaiter().GetResult().Status == "activity-unknown");
                    var fleet = new TrayFleetService(store, adapters);
                    var target = new TrayReviewedSession(a.Id, aSession.Id);
                    Check(SpinWait.SpinUntil(() => fleet.ActivationTarget(target).Status == "available", 8000));
                    var before = sessions.Resource(aSession);
                    var result = StopWhenReady(a.Id, aSession.Id);
                    Console.WriteLine($"Browser executable: {aSession.Executable}");
                    Console.WriteLine($"Seat A: {result.Status}, {before?.ProcessCount} processes, {before?.WorkingSet} bytes before, {result.After?.WorkingSet} after");
                    Check(result.Status == "closed-gracefully" && result.After?.ProcessCount == 0);
                    Check(sessions.Resource(bSession)?.ProcessCount > 0);

                    var unmanagedDir = paths.DirectoryAt("unmanaged-process");
                    var unmanagedSeat = Seat("unmanaged-guard", "custom-desktop");
                    store.SaveSeat(unmanagedSeat);
                    var controlInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                    foreach (var argument in new[] { "--hold", unmanagedDir, "unmanaged" }) controlInfo.ArgumentList.Add(argument);
                    using var control = Process.Start(controlInfo)!;
                    try
                    {
                        Check(SpinWait.SpinUntil(() => File.Exists(Path.Combine(unmanagedDir, "received.txt")), 5000));
                        var unowned = new Session(Guid.NewGuid(), unmanagedSeat.Id, unmanagedSeat.Adapter, unmanagedDir,
                            SessionState.Unknown, "", Environment.ProcessPath!, control.Id,
                            control.StartTime.ToFileTimeUtc(), DateTimeOffset.UtcNow);
                        unowned = unowned with { JobName = paths.JobName(unowned.Id) };
                        store.SaveSession(unowned);
                        var targetB = new TrayReviewedSession(b.Id, bSession.Id);
                        Check(SpinWait.SpinUntil(() => fleet.ActivationTarget(targetB).Status == "available", 8000));
                        var beforeFleet = sessions.Resource(bSession);
                        var hibernated = fleet.HibernateAsync([targetB, new(unmanagedSeat.Id, unowned.Id)]).GetAwaiter().GetResult();
                        Check(hibernated.Results[0].Status == "closed-gracefully" && store.Active(b.Id) is null);
                        Check(hibernated.Results[1].Status == "ownership-unavailable" && !control.HasExited);
                        Check(sessions.Resource(bSession) is null or { ProcessCount: 0 });
                        Console.WriteLine($"Close All Sessions: {beforeFleet?.ProcessCount} owned processes, {beforeFleet?.WorkingSet} bytes to zero; unmanaged fixture remained active");
                    }
                    finally
                    {
                        File.WriteAllText(Path.Combine(unmanagedDir, "exit"), "done");
                        control.WaitForExit(5000);
                        sessions.Recover();
                    }
                }
                finally
                {
                    if (bSession is not null)
                    {
                        var result = StopWhenReady(b.Id, bSession.Id);
                        Console.WriteLine($"Seat B cleanup: {result.Status}");
                        if (result.Status is not ("already-stopped" or "closed-gracefully")) StopFixture(store, bSession);
                    }
                    if (store.Active(a.Id) is { } stillActive) StopFixture(store, stillActive);
                }

                StopReport StopWhenReady(Guid seat, Guid sessionId)
                {
                    var timer = Stopwatch.StartNew();
                    StopReport result;
                    do
                    {
                        result = sessions.StopReviewedAsync(seat, sessionId).GetAwaiter().GetResult();
                        if (result.Status != "no-owned-window") break;
                        Thread.Sleep(300);
                    } while (timer.Elapsed < TimeSpan.FromSeconds(15));
                    return result;
                }
            });
        }

        Console.WriteLine($"Total {pass + fail}, passed {pass}, failed {fail}, elapsed {timerRun.ElapsedMilliseconds} ms.");
        return fail == 0 ? 0 : 1;

        void Test(string name, Action work)
        {
            try { work(); pass++; Console.WriteLine($"PASS {name}"); }
            catch (Exception e) { fail++; Console.Error.WriteLine($"FAIL {name}: {e}"); }
        }
    }

    private static IntPtr FindDashboardWindow(int processId, string scope)
    {
        IntPtr match = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            if (GetWindowThreadProcessId(window, out int owner) == 0 || owner != processId ||
                GetProp(window, "Morphflex.Dashboard." + scope) == IntPtr.Zero) return true;
            match = window;
            return false;
        }, IntPtr.Zero);
        return match;
    }

    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32")]
    private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr GetProp(IntPtr window, string name);
    [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);

    private static void SeedVisualFixture(string root, string language, bool populated)
    {
        var paths = new RuntimePaths(root);
        var store = new RegistryStore(paths);
        store.SaveSettings(new(language));
        if (!populated) return;

        var adapters = new Adapters(paths);
        var now = DateTimeOffset.UtcNow;
        (string Alias, string Name, string Adapter, string Plan, string Color)[] seats =
        [
            ("Codex-Studio", "Studio automation", "codex-cli", "Business", "#10B981"),
            ("Codex-Review", "Code review workspace", "codex-cli", "Business", "#60A5FA"),
            ("Gemini-Research", "Research browser", "gemini-web", "Ultra", "#8B9CF8"),
            ("ChatGPT-Writing", "Writing browser", "chatgpt-web", "Plus", "#E28BCB"),
            ("Claude-Specs", "Specification review", "claude-web", "Pro", "#D58A59"),
            ("Studio-Preview", "Local project preview", "custom-desktop", "Local", "#F59E0B")
        ];
        for (int i = 0; i < seats.Length; i++)
        {
            var item = seats[i];
            var baseSeat = Seat(item.Alias, item.Adapter) with { Provider = adapters.Get(item.Adapter).Provider };
            var account = new Account(Guid.NewGuid(), baseSeat.Provider, item.Name,
                $"seat{i + 1}@example.invalid", item.Plan, null, AccountState.Unverified, null, null);
            var seat = baseSeat with { Name = item.Name, BadgeColor = item.Color, AccountId = account.Id };
            if (i == seats.Length - 1)
                seat = seat with { Executable = Environment.ProcessPath, Arguments = ["--hold-visual", paths.At("visual-exit")] };
            store.SaveSeat(seat, account);
            if (i < 2)
            {
                var verified = account with { State = AccountState.Authenticated, Observed = now, Subject = $"visual-fixture-{i}" };
                var observed = i == 1 ? now.AddHours(-2) : now;
                store.SaveObservations(seat.Id, account.Id, new(AccountState.Authenticated, observed, "Visual fixture"),
                    verified with { Observed = observed },
                    [
                        new(Guid.NewGuid(), account.Id, "Codex", "Session", i == 0 ? 36 : 88, now.AddMinutes(96), observed, QuotaSource.Official, "fixture/primary"),
                        new(Guid.NewGuid(), account.Id, "Codex", "Weekly", i == 0 ? 16 : 41, now.AddDays(2), observed, QuotaSource.Official, "fixture/secondary")
                    ]);
            }
            if (i == 2)
                store.SaveQuota(new(Guid.NewGuid(), account.Id, "Gemini", "Daily", 56, now.AddHours(6), now, QuotaSource.Manual));
            if (i == seats.Length - 1)
            {
                store.SaveQuota(new(Guid.NewGuid(), account.Id, "Fixture workload", "Daily", 31, now.AddHours(8), now, QuotaSource.Manual));
                new SessionService(store, adapters).Launch(seat.Id);
            }
        }

    }

    private static int RunQuotaFixture(string home)
    {
        var mode = File.ReadAllText(Path.Combine(home, "quota-mode.txt"));
        if (!RequestIs("initialize")) return 1;
        Console.WriteLine("""{"id":1,"result":{}}""");
        if (!RequestIs("initialized")) return 1;
        if (mode is "browser" or "browser-cancel")
        {
            if (!RequestIs("account/login/start")) return 1;
            Console.WriteLine("""{"id":2,"result":{"type":"chatgpt","loginId":"3777a5db-8da5-46ed-b415-74d1d190d384","authUrl":"https://auth.openai.com/authorize?fixture=yes"}}""");
            if (mode == "browser")
                Console.WriteLine("""{"method":"account/login/completed","params":{"loginId":"3777a5db-8da5-46ed-b415-74d1d190d384","success":true}}""");
            return RequestIs("account/login/cancel") ? 0 : 1;
        }
        if (!RequestIs("account/read")) return 1;
        if (mode == "signed-out")
        {
            Console.WriteLine("""{"id":2,"result":{"account":null,"requiresOpenaiAuth":true}}""");
            return 0;
        }
        Console.WriteLine("""{"id":2,"result":{"account":{"type":"chatgpt","email":"quota-wire@example.invalid","planType":"business"}}}""");
        if (!RequestIs("account/rateLimits/read")) return 1;
        Console.WriteLine(mode switch
        {
            "expired" => """{"id":3,"error":{"code":-32603,"data":{"status":401}}}""",
            "empty" => """{"id":3,"result":{"rateLimitsByLimitId":{}}}""",
            _ => """{"id":3,"result":{"rateLimitsByLimitId":{"fixture":{"primary":{"usedPercent":37,"windowDurationMins":75,"resetsAt":4102444800}}}}}"""
        });
        return 0;

        static bool RequestIs(string method)
        {
            using var frame = JsonDocument.Parse(Console.ReadLine() ?? "{}");
            return frame.RootElement.TryGetProperty("method", out var name) && name.GetString() == method;
        }
    }

    private static Account Account(string name) => new(Guid.NewGuid(), "openai", name, null, null, null,
        AccountState.Unverified, null, null);

    private static TrayResponse ProvokeBridge(string exe, string root, string json)
    {
        var info = new ProcessStartInfo(Path.GetFullPath(exe))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false)
        };
        info.ArgumentList.Add("--root");
        info.ArgumentList.Add(root);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Bridge fixture failed to start.");
        try
        {
            using var frame = Frame(json);
            frame.CopyTo(process.StandardInput.BaseStream);
            process.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var response = TrayWire.ReadAsync<TrayResponse>(process.StandardOutput.BaseStream, TrayWire.ResponseLimit, timeout.Token)
                .WaitAsync(timeout.Token).GetAwaiter().GetResult();
            Check(process.WaitForExit(3000) && process.ExitCode == 0);
            return response;
        }
        finally
        {
            if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
        }
    }

    private static MemoryStream Frame(string json)
    {
        var payload = Encoding.UTF8.GetBytes(json);
        var bytes = new byte[payload.Length + 4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)payload.Length);
        payload.CopyTo(bytes, 4);
        return new(bytes);
    }

    private static void InvalidFrame(Action work)
    {
        try { work(); }
        catch (Exception e) when (e is JsonException or InvalidDataException or EndOfStreamException) { return; }
        throw new InvalidOperationException("Expected a framed protocol error.");
    }

    private sealed class FragmentedStream(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 2)], token);
    }
    private static Seat Seat(string alias, string adapter)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), alias, alias, adapter.StartsWith("custom", StringComparison.Ordinal) ? "custom" : "openai",
            adapter, null, null, null, null, [], [], alias[..Math.Min(3, alias.Length)], "#F18827", now, now);
    }

    private static void Check(bool value)
    {
        if (!value) throw new InvalidOperationException("Assertion failed.");
    }

    private static void StopFixture(RegistryStore store, Session session)
    {
        if (store.Paths.JobName(session.Id) != session.JobName)
            throw new InvalidOperationException("Fixture job identity mismatch.");
        var handle = OpenJobObject(8, false, session.JobName);
        if (handle == IntPtr.Zero) return;
        try
        {
            if (!TerminateJobObject(handle, 99)) throw new InvalidOperationException("Fixture cleanup could not terminate the test job.");
            Console.WriteLine($"Cleaned up test job {session.Id:N}.");
        }
        finally { CloseHandle(handle); }
    }

    private static int RunVsCodeFixture(string root, string launcher)
    {
        var basePath = FixturePath("native-experience-fixtures") + Path.DirectorySeparatorChar;
        if (!RuntimePaths.Absolute(root).StartsWith(basePath, StringComparison.OrdinalIgnoreCase)) return 2;
        var paths = new RuntimePaths(root);
        var store = new RegistryStore(paths);
        var service = new SessionService(store, new Adapters(paths));
        var first = MakeSeat("A");
        var second = MakeSeat("B");
        try
        {
            Launch(first);
            Launch(second);
            var a = GetWindow(first);
            var b = GetWindow(second);
            Check(a.ProcessId != b.ProcessId && a.WindowHandle != b.WindowHandle);
            var firstSession = store.Active(first.Id)!;
            var secondSession = store.Active(second.Id)!;
            Check(firstSession.ProjectPath == first.WorkingDirectory && secondSession.ProjectPath == second.WorkingDirectory &&
                firstSession.ProjectPath != secondSession.ProjectPath);
            var stop = service.StopReviewedAsync(first.Id, firstSession.Id).GetAwaiter().GetResult();
            Check(stop.Status == "closed-gracefully" && store.Active(first.Id) is null);
            Check(GetWindow(second).WindowHandle == b.WindowHandle);
            var secondStop = service.StopReviewedAsync(second.Id, secondSession.Id).GetAwaiter().GetResult();
            Check(secondStop.Status == "closed-gracefully" && store.Active(second.Id) is null);
            Console.WriteLine("PASS two installed VS Code windows used independent profile and project folders, and each closed independently");
            return 0;
        }
        finally
        {
            foreach (var seat in new[] { first, second })
                if (store.Active(seat.Id) is { } active) StopFixture(store, active);
        }

        Seat MakeSeat(string suffix)
        {
            var seat = Seat("vscode-fixture-" + suffix, "vscode") with
            {
                Provider = "microsoft", WorkingDirectory = paths.DirectoryAt("vscode-project-" + suffix)
            };
            store.SaveSeat(seat);
            var settings = Path.Combine(paths.SeatDirectory(seat.Id, "ide", "User"), "settings.json");
            RuntimePaths.WriteJson(settings, new Dictionary<string, string>
            {
                ["telemetry.telemetryLevel"] = "off", ["update.mode"] = "none", ["workbench.startupEditor"] = "none",
                ["window.title"] = "MORPHFLEX VS Code fixture " + suffix
            }, overwrite: false);
            return seat;
        }

        void Launch(Seat seat)
        {
            var start = new ProcessStartInfo(launcher) { UseShellExecute = false };
            foreach (var argument in new[] { "launch", "--seat", seat.Id.ToString("D"), "--root", paths.Root })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            if (!process.WaitForExit(10000)) { process.Kill(); process.WaitForExit(); throw new InvalidOperationException("VS Code launcher did not exit."); }
            Check(process.ExitCode == 0);
        }

        TrayActivationTarget GetWindow(Seat seat)
        {
            TrayActivationTarget result = new("not-ready");
            Check(SpinWait.SpinUntil(() =>
            {
                if (store.Active(seat.Id) is not { } session) return false;
                result = service.FindActivationTarget(seat.Id, session.Id);
                return result.Status == "available";
            }, 12000));
            return result;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr OpenJobObject(uint access, bool inherit, string name);
    [System.Runtime.InteropServices.DllImport("kernel32")]
    private static extern bool TerminateJobObject(IntPtr handle, uint code);
    [System.Runtime.InteropServices.DllImport("kernel32")]
    private static extern bool CloseHandle(IntPtr handle);

    private static void Throws(Action work)
    {
        try { work(); }
        catch (InputException) { return; }
        throw new InvalidOperationException("Expected validation to reject input.");
    }
}
