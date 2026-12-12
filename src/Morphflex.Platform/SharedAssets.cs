using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed record DeploymentPreview(Guid SeatId, Guid AssetId, int Version, string Path, string Sha256,
    string? ExistingSha256, bool Conflict, string? ConnectedService = null);
public sealed record DeploymentRecord(DeploymentPreview Preview, DateTimeOffset Timestamp);
public sealed record SeatBlueprint(string Alias, string Name, string Provider, string Adapter, string Badge, string BadgeColor);
public sealed record MetadataBackup(int Schema, IReadOnlyList<SeatBlueprint> Seats, Settings Settings);

public sealed class SharedAssets(RegistryStore store)
{
    private const int MaxBody = 262144;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public SharedAsset Save(Guid id, string name, AssetKind kind, int expectedVersion, string body,
        string[] tags, string[] adapters)
    {
        Rules.Text(name, 100);
        if (!Enum.IsDefined(kind) || Utf8.GetByteCount(body) > MaxBody || string.IsNullOrWhiteSpace(body) ||
            body.Contains('\0') || tags.Length > 20 || adapters.Length > 30 ||
            adapters.Any(x => !Rules.Identifier(x)))
            throw new InputException("Check asset content, size, category, and compatibility identifiers.");
        foreach (var tag in tags) Rules.Text(tag, 48);
        if (kind == AssetKind.Mcp)
        {
            using var json = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 24 });
            if (json.RootElement.ValueKind != JsonValueKind.Object)
                throw new InputException("An MCP asset must be a JSON object.");
            CheckMcpCredentials(json.RootElement);
        }
        return store.SaveAsset(new(id, name, kind, expectedVersion, body, Hash(Utf8.GetBytes(body)),
            tags, adapters, DateTimeOffset.UtcNow), expectedVersion);
    }

    private static void CheckMcpCredentials(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in item.EnumerateArray()) CheckMcpCredentials(entry);
            return;
        }
        if (item.ValueKind != JsonValueKind.Object) return;
        foreach (var field in item.EnumerateObject())
        {
            var key = field.Name.ToLowerInvariant();
            if (key is "env" or "headers" or "http_headers")
            {
                if (field.Value.ValueKind != JsonValueKind.Object)
                    throw new InputException("MCP environment and header fields must contain named placeholders.");
                foreach (var entry in field.Value.EnumerateObject())
                    if (!IsPlaceholder(entry.Value))
                        throw new InputException("Use environment placeholders for MCP environment and header values.");
            }
            else if ((key is "token" or "access_token" or "api_key" or "apikey" or "authorization" or "password" or "client_secret") &&
                !IsPlaceholder(field.Value))
                throw new InputException("Use a placeholder for the MCP credential.");
            else CheckMcpCredentials(field.Value);
        }
    }

    private static bool IsPlaceholder(JsonElement value) => value.ValueKind == JsonValueKind.String &&
        Regex.IsMatch(value.GetString()!, @"\A(?:Bearer )?\$\{[A-Za-z_][A-Za-z0-9_]{0,79}\}\z", RegexOptions.CultureInvariant);

    public string ImportText(string path)
    {
        RuntimePaths.Inspect(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".md" or ".txt" or ".json")) throw new InputException("Import text, Markdown, or JSON files.");
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > MaxBody) throw new InputException("Asset exceeds the size limit.");
        using var reader = new StreamReader(input, Utf8, true);
        return reader.ReadToEnd();
    }

    public void Export(SharedAsset asset, string path) => RuntimePaths.Atomic(path, Utf8.GetBytes(asset.Body), overwrite: false);

    public DeploymentPreview Preview(SharedAsset asset, Seat seat) => BuildDeployment(asset, seat).Preview;

    private (DeploymentPreview Preview, byte[] Content) BuildDeployment(SharedAsset asset, Seat seat)
    {
        if (asset.Adapters.Length != 0 && !asset.Adapters.Contains(seat.Adapter))
            throw new InputException("This asset is not marked compatible with the seat.");
        if (asset.Kind is AssetKind.Rules or AssetKind.Skills && seat.Adapter != "codex-cli")
            throw new InputException("Direct rules and skills deployment is available for Codex CLI.");
        var body = Utf8.GetBytes(asset.Body);
        if (!StringComparer.Ordinal.Equals(asset.Sha256, Hash(body))) throw new InputException("Asset checksum verification failed.");
        if (asset.Kind == AssetKind.Mcp)
            return BuildMcpDeployment(asset, seat);
        var path = asset.Kind switch
        {
            AssetKind.Rules => Path.Combine(store.Paths.SeatDirectory(seat.Id, "home"), "AGENTS.md"),
            AssetKind.Skills => Path.Combine(store.Paths.SeatDirectory(seat.Id, "home", "skills", $"morphflex-{asset.Id:N}"), "SKILL.md"),
            _ => Path.Combine(store.Paths.SeatDirectory(seat.Id, "workspace-state"), $"prompt-{asset.Id:N}.md")
        };
        var old = ExistingHash(path);
        var last = Journal(seat.Id, asset.Id);
        return (new(seat.Id, asset.Id, asset.Version, path, asset.Sha256, old,
            old is not null && (last is null || (old != last.Preview.Sha256 && old != last.Preview.ExistingSha256))), body);
    }

    private (DeploymentPreview Preview, byte[] Content) BuildMcpDeployment(SharedAsset asset, Seat seat)
    {
        if (seat.Adapter != "codex-cli")
            throw new InputException("Managed HTTPS MCP deployment is available for Codex CLI seats.");
        using var json = JsonDocument.Parse(asset.Body, new JsonDocumentOptions { MaxDepth = 24 });
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("mcpServers", out var servers) ||
            servers.ValueKind != JsonValueKind.Object)
            throw new InputException("Use an MCP JSON object with a single HTTPS server.");
        var endpoints = servers.EnumerateObject().Take(2).ToArray();
        if (endpoints.Length != 1 || endpoints[0].Value.ValueKind != JsonValueKind.Object)
            throw new InputException("Deploy one HTTP server per asset. Other MCP formats are available for export.");
        var fields = endpoints[0].Value.EnumerateObject().ToArray();
        if (fields.Length is < 1 or > 2 || fields.Select(x => x.Name).Distinct().Count() != fields.Length ||
            fields.Any(x => x.Name is not ("url" or "type") ||
                (x.Name == "type" && (x.Value.ValueKind != JsonValueKind.String || x.Value.GetString() != "http"))) ||
            !endpoints[0].Value.TryGetProperty("url", out var url) || url.ValueKind != JsonValueKind.String)
            throw new InputException("Use an HTTPS URL without commands, headers, or credentials.");
        var endpoint = Rules.Https(url.GetString()!).AbsoluteUri;
        if (endpoint.Contains('\'')) throw new InputException("The endpoint URL must escape apostrophes.");

        var path = Path.Combine(store.Paths.SeatDirectory(seat.Id, "home"), "config.toml");
        RuntimePaths.Inspect(path);
        byte[]? existing = File.Exists(path) ? ReadBounded(path) : null;
        var old = existing is null ? null : Hash(existing);
        var previous = Journal(seat.Id, asset.Id);
        string original;
        try { original = existing is null ? "" : Utf8.GetString(existing); }
        catch (DecoderFallbackException) { throw new InputException("The existing Codex configuration is not valid UTF-8."); }
        string start = $"\n# MORPHFLEX MCP {asset.Id:N}\n";
        string end = $"# END MORPHFLEX MCP {asset.Id:N}\n";
        bool conflict = previous is not null && old != previous.Preview.Sha256 && old != previous.Preview.ExistingSha256;
        if (!conflict && previous is not null && old == previous.Preview.Sha256)
        {
            int begin = original.IndexOf(start, StringComparison.Ordinal);
            if (begin < 0 || !original.EndsWith(end, StringComparison.Ordinal)) conflict = true;
            else original = original[..begin];
        }
        else if (!conflict)
        {
            conflict = original.Contains("mcp_servers", StringComparison.OrdinalIgnoreCase) ||
                original.Contains("MORPHFLEX MCP", StringComparison.Ordinal) ||
                original.Contains("\"\"\"", StringComparison.Ordinal) ||
                original.Contains("'''", StringComparison.Ordinal);
        }
        string block = $"[mcp_servers.morphflex_{asset.Id:N}]\nurl = '{endpoint}'\n" +
            "enabled = true\ndefault_tools_approval_mode = 'prompt'\n";
        var proposed = Utf8.GetBytes(original + start + block + end);
        if (proposed.Length > MaxBody) throw new InputException("The planned Codex configuration is too large.");
        return (new(seat.Id, asset.Id, asset.Version, path, Hash(proposed), old, conflict, endpoint), proposed);
    }

    public void Deploy(DeploymentPreview approved, bool authorizeConnection = false) => store.Paths.Locked(() =>
    {
        var asset = store.AssetVersions(approved.AssetId).FirstOrDefault(x => x.Version == approved.Version) ??
            throw new InputException("Asset version is unavailable.");
        var seat = store.Seat(approved.SeatId) ?? throw new InputException("Seat is unavailable.");
        if (store.Active(seat.Id) is not null) throw new InputException("Close the seat before deploying shared assets.");
        var (preview, content) = BuildDeployment(asset, seat);
        if (preview != approved || preview.Conflict)
            throw new InputException("The target changed or has independent content. Review the preview again.");
        if (preview.ConnectedService is not null && !authorizeConnection)
            throw new InputException("Authorize the previewed MCP endpoint before enabling it.");
        if (preview.ExistingSha256 == preview.Sha256) return 0;
        var backup = BackupDirectory(seat.Id, asset.Id);
        if (preview.ExistingSha256 is { } existing)
        {
            var saved = Path.Combine(backup, existing + ".txt");
            if (!File.Exists(saved)) RuntimePaths.Atomic(saved, ReadBounded(preview.Path), overwrite: false);
            if (ExistingHash(saved) != existing) throw new InputException("Backup checksum verification failed.");
        }
        if (!StringComparer.Ordinal.Equals(ExistingHash(preview.Path), preview.ExistingSha256))
            throw new InputException("The target changed during deployment.");
        RuntimePaths.WriteJson(Path.Combine(backup, "deployment.json"), new DeploymentRecord(preview, DateTimeOffset.UtcNow));
        RuntimePaths.Atomic(preview.Path, content);
        if (!StringComparer.Ordinal.Equals(ExistingHash(preview.Path), preview.Sha256))
            throw new InputException("The deployed file could not be verified.");
        store.Audit("asset-deployed");
        return 0;
    });

    public void Rollback(Guid seatId, Guid assetId) => store.Paths.Locked(() =>
    {
        if (store.Active(seatId) is not null) throw new InputException("Close the seat before rolling back an asset.");
        var record = Journal(seatId, assetId) ?? throw new InputException("No deployment is available to roll back.");
        var seat = store.Seat(seatId) ?? throw new InputException("Seat is unavailable.");
        var asset = store.AssetVersions(assetId).FirstOrDefault(x => x.Version == record.Preview.Version) ??
            throw new InputException("The deployed asset version is unavailable.");
        var current = Preview(asset, seat);
        if (!StringComparer.Ordinal.Equals(current.Path, record.Preview.Path) || current.Conflict)
            throw new InputException("The deployment target has independent changes.");
        if (current.ExistingSha256 == record.Preview.ExistingSha256) return 0;
        if (current.ExistingSha256 != record.Preview.Sha256)
            throw new InputException("The target changed after deployment. Rollback was skipped.");
        if (record.Preview.ExistingSha256 is { } previous)
        {
            var file = store.Paths.At("backups", "assets", seatId.ToString("N"), assetId.ToString("N"), previous + ".txt");
            var bytes = ReadBounded(file);
            if (Hash(bytes) != previous) throw new InputException("Backup checksum verification failed.");
            RuntimePaths.Atomic(current.Path, bytes);
        }
        else File.Delete(current.Path);
        store.Audit("asset-rollback");
        return 0;
    });

    private string BackupDirectory(Guid seat, Guid asset) =>
        store.Paths.DirectoryAt("backups", "assets", seat.ToString("N"), asset.ToString("N"));

    private DeploymentRecord? Journal(Guid seat, Guid asset)
    {
        var path = store.Paths.At("backups", "assets", seat.ToString("N"), asset.ToString("N"), "deployment.json");
        return File.Exists(path) ? RuntimePaths.ReadJson<DeploymentRecord>(path, 8192) : null;
    }

    private static string? ExistingHash(string path)
    {
        RuntimePaths.Inspect(path);
        return File.Exists(path) ? Hash(ReadBounded(path)) : null;
    }

    private static byte[] ReadBounded(string file)
    {
        RuntimePaths.Inspect(file);
        using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > MaxBody) throw new InputException("The existing target exceeds the asset size limit.");
        var bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        return bytes;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public void ExportMetadata(string file) => RuntimePaths.WriteJson(file, new MetadataBackup(1,
        store.Catalog().Seats.Select(x => new SeatBlueprint(x.Alias, x.Name, x.Provider, x.Adapter, x.Badge, x.BadgeColor)).ToArray(),
        store.LoadSettings()), overwrite: false);

    public int ImportMetadata(string file, Adapters adapters)
    {
        var backup = RuntimePaths.ReadJson<MetadataBackup>(file, 131072);
        if (backup.Schema != 1 || backup.Seats is null || backup.Seats.Count > 500)
            throw new InputException("Unsupported metadata backup.");
        var existing = store.Catalog().Seats.Select(x => x.Alias).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;
        var add = new List<Seat>();
        foreach (var item in backup.Seats)
        {
            if (!existing.Add(item.Alias) || item.Adapter == "custom-web") continue;
            var seat = new Seat(Guid.NewGuid(), item.Alias, item.Name, item.Provider, item.Adapter, null, null, null,
                null, [], [], item.Badge, item.BadgeColor, now, now);
            adapters.Validate(seat);
            add.Add(seat);
        }
        foreach (var seat in add) store.SaveSeat(seat);
        if (backup.Settings is { Language: "en" or "vi" }) store.SaveSettings(backup.Settings);
        return add.Count;
    }
}
