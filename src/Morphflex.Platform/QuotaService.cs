using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class QuotaService(RegistryStore store, Adapters adapters)
{
    private readonly QuotaRefreshGate requests = new(store.Paths);

    public async Task<string> RefreshAsync(Seat seat, Account account, CancellationToken cancellation = default)
    {
        if (seat.Adapter != "codex-cli" || seat.AccountId != account.Id) return "quota-unavailable";
        cancellation.ThrowIfCancellationRequested();
        using var accountLease = requests.TryAccount(account.Id);
        if (accountLease is null) return "refresh-busy";
        using var slot = await requests.WaitForSlotAsync(cancellation).ConfigureAwait(false);
        return slot is null ? "refresh-busy" : await RefreshCore(seat, account, cancellation).ConfigureAwait(false);
    }

    private async Task<string> RefreshCore(Seat seat, Account account, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var plan = store.Paths.Locked(() =>
            {
                var current = store.Seat(seat.Id);
                return current is { Adapter: "codex-cli", Archived: false } && current.AccountId == account.Id
                    ? adapters.Plan(current, telemetry: true) : null;
            }, timeout.Token);
            if (plan is null) return "quota-unavailable";
            var info = new ProcessStartInfo(plan.Executable)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = plan.WorkingDirectory,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8
            };
            info.Environment.Clear();
            foreach (var pair in plan.Environment) info.Environment[pair.Key] = pair.Value;
            foreach (var argument in plan.Arguments) info.ArgumentList.Add(argument);

            using var server = Process.Start(info) ?? throw new InputException("Codex App Server could not start.");
            using var reader = new LineReader(server.StandardOutput);
            var drain = server.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            try
            {
                store.Audit("codex-probe-requested");
                await Send(server, """{"id":1,"method":"initialize","params":{"clientInfo":{"name":"morphflex","version":"0.1.0"},"capabilities":{"explicitGatewayOauth":true}}}""", timeout.Token);
                await ReadReply(reader, 1, timeout.Token);
                await Send(server, """{"method":"initialized"}""", timeout.Token);
                await Send(server, """{"id":2,"method":"account/read","params":{"refreshToken":false}}""", timeout.Token);
                JsonElement data;
                try { data = await ReadReply(reader, 2, timeout.Token); }
                catch (ProviderReauthenticationException)
                {
                    return RecordReauthentication(seat, account);
                }
                var observed = DateTimeOffset.UtcNow;
                var current = ParseAccount(account, data, observed);
                if (current is null)
                {
                    store.SaveObservations(seat.Id, account.Id, new(AccountState.Unavailable, observed, "Codex App Server"));
                    return "quota-unavailable";
                }
                if (IdentityChanged(account, current))
                {
                    store.SaveObservations(seat.Id, account.Id, new(AccountState.Unverified, observed, "Codex App Server", true));
                    return "identity-changed";
                }
                var auth = new SeatAuthentication(current.State, observed, "Codex App Server");
                if (current.State == AccountState.SignedOut)
                {
                    store.SaveObservations(seat.Id, account.Id, auth);
                    return "provider-signed-out";
                }

                IReadOnlyList<QuotaBucket> quotas;
                try
                {
                    await Send(server, """{"id":3,"method":"account/rateLimits/read"}""", timeout.Token);
                    quotas = ParseQuotas(current.Id, await ReadReply(reader, 3, timeout.Token), observed);
                }
                catch (ProviderReauthenticationException)
                {
                    return RecordReauthentication(seat, account);
                }
                catch (Exception e) when (!cancellation.IsCancellationRequested && e is
                    (InputException or IOException or JsonException or OperationCanceledException))
                {
                    return store.SaveObservations(seat.Id, account.Id, auth, current) ? "quota-unavailable" : "identity-changed";
                }
                if (!store.SaveObservations(seat.Id, account.Id, auth, current, quotas.Count > 0 ? quotas : null))
                    return "identity-changed";
                store.Audit("codex-probe-complete");
                return quotas.Count == 0 ? "quota-unavailable" : "quota-refreshed";
            }
            finally
            {
                try { server.StandardInput.Close(); }
                catch (IOException) { }
                if (!server.WaitForExit(500))
                {
                    try { server.Kill(); }
                    catch (InvalidOperationException) { }
                }
                await timeout.CancelAsync().ConfigureAwait(false);
                try { await drain.ConfigureAwait(false); }
                catch (Exception e) when (e is IOException or OperationCanceledException) { }
            }
        }
        catch (Exception e) when (!cancellation.IsCancellationRequested && e is
            (InputException or System.ComponentModel.Win32Exception or InvalidOperationException or IOException or JsonException or OperationCanceledException))
        {
            store.Audit("codex-probe-unavailable");
            store.SaveObservations(seat.Id, account.Id, new(AccountState.Unavailable, DateTimeOffset.UtcNow, "Codex App Server"));
            return "quota-unavailable";
        }
    }

    private string RecordReauthentication(Seat seat, Account account)
    {
        store.SaveObservations(seat.Id, account.Id, new(AccountState.ReauthenticationRequired,
            DateTimeOffset.UtcNow, "Codex App Server"));
        store.Audit("codex-probe-auth-required");
        return "reauthentication-required";
    }

    public static bool RequiresReauthentication(JsonElement error)
    {
        if (error.ValueKind != JsonValueKind.Object) return false;
        if (error.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number &&
            code.TryGetInt32(out int status) && status == 401) return true;
        return error.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("status", out var http) && http.ValueKind == JsonValueKind.Number &&
            http.TryGetInt32(out status) && status == 401;
    }

    private sealed class ProviderReauthenticationException : Exception;

    private static bool IdentityChanged(Account current, Account observed) =>
        observed.State == AccountState.Authenticated &&
        ((current.Subject is not null && observed.Subject is not null && current.Subject != observed.Subject) ||
         (current.State == AccountState.Authenticated && (current.Subject is null || observed.Subject is null) &&
          current.Email is not null && observed.Email is not null &&
          !StringComparer.OrdinalIgnoreCase.Equals(current.Email, observed.Email)));

    public static Account? ParseAccount(Account account, JsonElement result, DateTimeOffset observed)
    {
        if (!result.TryGetProperty("account", out var info)) return null;
        if (info.ValueKind == JsonValueKind.Null)
            return account with { State = AccountState.SignedOut, Observed = observed, Evidence = "Codex App Server" };
        if (info.ValueKind != JsonValueKind.Object || String(info, "type") is not ("chatgpt" or "chatgptPersonalAccessToken"))
            return null;
        return account with
        {
            Email = String(info, "email"), Subject = String(result, "userId"),
            Subscription = String(info, "planType") ?? account.Subscription, State = AccountState.Authenticated,
            Evidence = "Codex App Server", Observed = observed
        };
    }

    public static IReadOnlyList<QuotaBucket> ParseQuotas(Guid account, JsonElement result, DateTimeOffset time)
    {
        var list = new List<QuotaBucket>();
        if (result.TryGetProperty("rateLimitsByLimitId", out var byId) && byId.ValueKind == JsonValueKind.Object)
            foreach (var item in byId.EnumerateObject().Take(50)) AddSnapshot(item.Value, item.Name);
        if (list.Count == 0 && result.TryGetProperty("rateLimits", out var main)) AddSnapshot(main, "codex");
        return list;

        void AddSnapshot(JsonElement bucket, string key)
        {
            if (bucket.ValueKind != JsonValueKind.Object || key.Length > 100 || key.Any(char.IsControl)) return;
            var product = String(bucket, "limitName") ?? key;
            foreach (var name in new[] { "primary", "secondary" })
            {
                if (!bucket.TryGetProperty(name, out var window) || window.ValueKind != JsonValueKind.Object) continue;
                decimal? used = window.TryGetProperty("usedPercent", out var pct) && pct.ValueKind == JsonValueKind.Number &&
                    pct.TryGetDecimal(out var value) && value is >= 0 and <= 100 ? value : null;
                var duration = window.TryGetProperty("windowDurationMins", out var minutes) && minutes.ValueKind == JsonValueKind.Number &&
                    minutes.TryGetInt32(out int min) && min > 0 ? $"{min} min" : name;
                DateTimeOffset? reset = null;
                if (window.TryGetProperty("resetsAt", out var epoch) && epoch.ValueKind == JsonValueKind.Number &&
                    epoch.TryGetInt64(out long seconds) && seconds is >= 0 and <= 253402300799)
                    reset = DateTimeOffset.FromUnixTimeSeconds(seconds);
                list.Add(new(Guid.NewGuid(), account, product, duration, used, reset, time, QuotaSource.Official, key + "/" + name));
            }
        }
    }

    private static string? String(JsonElement value, string property)
    {
        if (!value.TryGetProperty(property, out var field) || field.ValueKind != JsonValueKind.String) return null;
        var data = field.GetString();
        return data is { Length: > 0 and <= 128 } && !data.Any(char.IsControl) ? data : null;
    }

    private static async Task Send(Process server, string payload, CancellationToken token)
    {
        await server.StandardInput.WriteLineAsync(payload.AsMemory(), token).ConfigureAwait(false);
        await server.StandardInput.FlushAsync(token).ConfigureAwait(false);
    }

    private static async Task<JsonElement> ReadReply(LineReader reader, int id, CancellationToken token)
    {
        for (int i = 0; i < 150; i++)
        {
            var line = await reader.ReadAsync(token).ConfigureAwait(false);
            using var document = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("id", out var incoming) || incoming.ValueKind != JsonValueKind.Number ||
                !incoming.TryGetInt32(out int value) || value != id) continue;
            if (root.TryGetProperty("result", out var answer) && answer.ValueKind == JsonValueKind.Object)
                return answer.Clone();
            if (root.TryGetProperty("error", out var error) && RequiresReauthentication(error))
                throw new ProviderReauthenticationException();
            throw new InputException("The provider did not return the requested capability.");
        }
        throw new InputException("No matching provider response was received.");
    }

    private sealed class LineReader(StreamReader reader) : IDisposable
    {
        private readonly char[] buffer = ArrayPool<char>.Shared.Rent(4096);
        private int start, end;

        public async Task<string> ReadAsync(CancellationToken token)
        {
            var line = new StringBuilder();
            while (line.Length < 131072)
            {
                if (start == end)
                {
                    start = 0;
                    end = await reader.ReadAsync(buffer.AsMemory(0, 4096), token).ConfigureAwait(false);
                    if (end == 0) throw new EndOfStreamException();
                }
                int newline = Array.IndexOf(buffer, '\n', start, end - start);
                int stop = newline < 0 ? end : newline;
                line.Append(buffer, start, stop - start);
                start = newline < 0 ? stop : stop + 1;
                if (newline >= 0 && line.Length <= 131072) return line.ToString();
            }
            throw new InputException("The provider reply exceeded the size limit.");
        }

        public void Dispose() => ArrayPool<char>.Shared.Return(buffer, clearArray: true);
    }
}
