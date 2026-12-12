using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class CodexBrowserLogin : IAsyncDisposable
{
    private readonly Process server;
    private readonly FileStream lease;
    private readonly Task drain;
    private readonly Guid loginId;
    public Uri Url { get; }

    private CodexBrowserLogin(Process server, FileStream lease, Task drain, Guid loginId, Uri url) =>
        (this.server, this.lease, this.drain, this.loginId, Url) = (server, lease, drain, loginId, url);

    public static async Task<CodexBrowserLogin> OpenAsync(RegistryStore store, Adapters adapters, Guid seatId, CancellationToken token)
    {
        var (plan, lease) = store.Paths.Locked(() =>
        {
            if (store.Seat(seatId) is not { Adapter: "codex-cli", Archived: false } seat || store.Active(seatId) is not null)
                throw new InputException("Close the seat terminal before opening a Codex sign-in session.");
            var plan = adapters.Plan(seat, telemetry: true);
            try { return (plan, OpenLease(store.Paths, seatId)); }
            catch (IOException) { throw new InputException("A browser sign-in is already open for this seat."); }
        }, token);

        Process? server = null;
        Task? drain = null;
        try
        {
            var info = new ProcessStartInfo(plan.Executable)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = plan.WorkingDirectory,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8
            };
            info.Environment.Clear();
            foreach (var pair in plan.Environment) info.Environment[pair.Key] = pair.Value;
            foreach (var argument in plan.Arguments) info.ArgumentList.Add(argument);
            server = Process.Start(info) ?? throw new InputException("Codex App Server could not start.");
            drain = server.StandardError.BaseStream.CopyToAsync(Stream.Null);
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(token);
            startup.CancelAfter(TimeSpan.FromSeconds(20));
            await Send(server, """{"id":1,"method":"initialize","params":{"clientInfo":{"name":"morphflex","version":"0.2.0"}}}""", startup.Token);
            await ReadUntil(server, reply => Matches(reply, 1), startup.Token);
            await Send(server, """{"method":"initialized"}""", startup.Token);
            await Send(server, """{"id":2,"method":"account/login/start","params":{"type":"chatgpt"}}""", startup.Token);
            var reply = await ReadUntil(server, result => Matches(result, 2), startup.Token);
            if (!reply.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object ||
                !result.TryGetProperty("loginId", out var id) || id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var loginId) ||
                !result.TryGetProperty("authUrl", out var link) || link.ValueKind != JsonValueKind.String ||
                !TryOfficialUrl(link.GetString(), out var url)) throw new InputException("Codex did not start browser sign-in.");
            return new(server, lease, drain, loginId, url!);
        }
        catch
        {
            try { if (server is not null) await CloseServer(server, drain); }
            finally { lease.Dispose(); }
            throw;
        }
    }

    public async Task<bool> WaitAsync(CancellationToken token)
    {
        var reply = await ReadUntil(server, message => message.TryGetProperty("method", out var method) &&
            method.ValueKind == JsonValueKind.String && method.GetString() == "account/login/completed" &&
            message.TryGetProperty("params", out var data) && data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("loginId", out var id) && id.ValueKind == JsonValueKind.String &&
            id.TryGetGuid(out var candidate) && candidate == loginId, token);
        return reply.GetProperty("params").TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!server.HasExited)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                try
                {
                    var cancel = JsonSerializer.Serialize(new { id = 3, method = "account/login/cancel", @params = new { loginId } });
                    await Send(server, cancel, timeout.Token);
                }
                catch (Exception e) when (e is IOException or InvalidOperationException or OperationCanceledException) { }
            }
        }
        finally
        {
            try { await CloseServer(server, drain); }
            finally { lease.Dispose(); }
        }
    }

    internal static FileStream OpenLease(RuntimePaths paths, Guid seatId) => new(
        paths.At("seats", seatId.ToString("N"), "browser-sign-in.lock"), FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

    public static bool TryOfficialUrl(string? text, out Uri? url) => Uri.TryCreate(text, UriKind.Absolute, out url) &&
        url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && string.IsNullOrEmpty(url.UserInfo) &&
        url.IdnHost is "auth.openai.com" or "chatgpt.com";

    private static bool Matches(JsonElement reply, int expected) => reply.TryGetProperty("id", out var id) &&
        id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out int value) && value == expected;

    private static async Task Send(Process process, string frame, CancellationToken token)
    {
        await process.StandardInput.WriteLineAsync(frame.AsMemory(), token);
        await process.StandardInput.FlushAsync(token);
    }

    private static async Task<JsonElement> ReadUntil(Process process, Func<JsonElement, bool> predicate, CancellationToken token)
    {
        while (await process.StandardOutput.ReadLineAsync(token) is { Length: > 0 and <= 1_048_576 } line)
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && predicate(root)) return root.Clone();
        }
        throw new InputException("Codex closed its browser sign-in connection.");
    }

    private static async Task CloseServer(Process process, Task? drain)
    {
        using (process)
        {
            try { process.StandardInput.Close(); }
            catch (IOException) { }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                try { process.Kill(); }
                catch (InvalidOperationException) { }
            }
            if (drain is not null)
                try { await drain.WaitAsync(TimeSpan.FromSeconds(1)); }
                catch (Exception e) when (e is IOException or TimeoutException) { }
        }
    }
}
