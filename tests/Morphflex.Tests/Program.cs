using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Morphflex.Core;
using Morphflex.Platform;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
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
            RuntimePaths.Atomic(Path.Combine(cliHome, "fixture-state.txt"),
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
        if (args is ["--cleanup-browser", var browserRoot])
        {
            var tools = Path.GetFullPath(".tooling/release-smoke");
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

        var rootParent = args.Length != 0 ? Path.GetFullPath(args[0]) : Path.GetFullPath(".tooling/fixtures");
        Directory.CreateDirectory(rootParent);
        var paths = new RuntimePaths(Path.Combine(rootParent, Guid.NewGuid().ToString("N")));
        var store = new RegistryStore(paths);
        var adapters = new Adapters(paths);
        var sessions = new SessionService(store, adapters);
        var assets = new SharedAssets(store);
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
            fleet.UpdatePreferences(new(true, null, null));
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
            var a = adapters.Plan(one);
            var b = adapters.Plan(two);
            Check(a.Arguments[0].StartsWith("--user-data-dir=") && b.Arguments[0].StartsWith("--user-data-dir="));
            Check(a.Arguments[0] != b.Arguments[0] && a.Arguments.All(x => !x.Contains("no-sandbox")));
            var codexExe = paths.At("codex.exe");
            File.Copy(Environment.ProcessPath!, codexExe);
            var cli = adapters.Plan(Seat("fixture-cli", "codex-cli") with { Executable = codexExe });
            Check(cli.Environment["CODEX_HOME"].Contains("seats"));
            Check(cli.NewConsole && !cli.Environment.ContainsKey("OPENAI_API_KEY"));
            Throws(() => adapters.Plan(one with { Arguments = ["--no-sandbox"] }));
        });
        Test("asset conflict, versioning and rollback", () =>
        {
            var seat = Seat("asset-seat", "codex-cli");
            store.SaveSeat(seat);
            var first = assets.Save(Guid.NewGuid(), "fixture", AssetKind.Rules, 0, "# First", [], []);
            var initial = assets.Preview(first, seat);
            assets.Deploy(initial);
            Check(File.ReadAllText(initial.Path) == "# First");
            var second = assets.Save(first.Id, first.Name, first.Kind, 1, "# Second", ["fixture"], ["codex-cli"]);
            Throws(() => assets.Save(first.Id, first.Name, first.Kind, 1, "# Stale", [], []));
            assets.Deploy(assets.Preview(second, seat));
            assets.Rollback(seat.Id, second.Id);
            Check(File.ReadAllText(initial.Path) == "# First");
            File.WriteAllText(initial.Path, "# Independent edit");
            Check(assets.Preview(second, seat).Conflict);
            Throws(() => assets.Deploy(assets.Preview(second, seat)));
            Throws(() => assets.Rollback(seat.Id, second.Id));
        });
        Test("bounded import and non-secret metadata backup", () =>
        {
            var file = paths.At("metadata.json");
            assets.ExportMetadata(file);
            var json = File.ReadAllText(file);
            Check(!json.Contains("fixture@example.invalid") && !json.Contains("workingDirectory") && !json.Contains("accountId"));
            var blocked = paths.At("secrets.exe");
            File.WriteAllText(blocked, "fixture");
            Throws(() => assets.ImportText(blocked));
        });
        Test("MCP import rejects inline credentials", () =>
        {
            Throws(() => assets.Save(Guid.NewGuid(), "MCP fixture", AssetKind.Mcp, 0,
                """{"mcpServers":{"fixture":{"env":{"TEST_TOKEN":"synthetic-inline-value"}}}}""", [], []));
            var safe = assets.Save(Guid.NewGuid(), "MCP fixture", AssetKind.Mcp, 0,
                """{"mcpServers":{"fixture":{"env":{"TEST_TOKEN":"${TEST_TOKEN}"}}}}""", [], []);
            Check(safe.Version == 1);
        });
        Test("redacted event codes", () =>
        {
            store.Audit("fixture-approved");
            bool blocked = false;
            try { store.Audit("Bearer fixture-dummy-secret"); }
            catch (ArgumentOutOfRangeException) { blocked = true; }
            Check(blocked && !File.ReadAllText(paths.At("logs", "events.log")).Contains("fixture-dummy-secret"));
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
            Test("two native CLI launches write to different CODEX_HOME fixtures", () =>
            {
                var binary = paths.DirectoryAt("cli-bin");
                foreach (var item in Directory.EnumerateFiles(AppContext.BaseDirectory))
                    File.Copy(item, Path.Combine(binary, Path.GetFileName(item)));
                var executable = Path.Combine(binary, "codex.exe");
                File.Copy(Environment.ProcessPath!, executable);
                var one = Seat("cli-live-a", "codex-cli") with { Executable = executable };
                var two = Seat("cli-live-b", "codex-cli") with { Executable = executable };
                store.SaveSeat(one);
                store.SaveSeat(two);
                var first = sessions.Launch(one.Id);
                var second = sessions.Launch(two.Id);
                Check(first.RootPid != second.RootPid && first.ProjectPath != second.ProjectPath);
                var a = paths.At("seats", one.Id.ToString("N"), "home", "fixture-state.txt");
                var b = paths.At("seats", two.Id.ToString("N"), "home", "fixture-state.txt");
                Check(SpinWait.SpinUntil(() => File.Exists(a) && File.Exists(b), 10000));
                Check(File.ReadAllText(a) == first.ProjectPath && File.ReadAllText(b) == second.ProjectPath);
                sessions.Recover();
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
                        File.Exists(paths.At("seats", a.Id.ToString("N"), "browser", "Local State")) &&
                        File.Exists(paths.At("seats", b.Id.ToString("N"), "browser", "Local State")), 12000));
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
            Console.WriteLine($"Cleaned up synthetic browser job {session.Id:N}.");
        }
        finally { CloseHandle(handle); }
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
