using Morphflex.Core;
using System.Text.Json.Serialization;

namespace Morphflex.Platform;

public sealed record LaunchPlan(string Executable, string WorkingDirectory, IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string,string> Environment, bool NewConsole);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExtensionManifest(string Id, string Name, string Website);
internal sealed record BrowserProfile(string Executable);

public sealed class Adapters(RuntimePaths paths)
{
    private const Capability Web = Capability.Web | Capability.SeparateProfile | Capability.Parallel | Capability.Shortcut | Capability.GracefulClose;
    private const Capability Cli = Capability.Cli | Capability.Shortcut | Capability.Parallel;
    private const Capability Desktop = Capability.Desktop | Capability.Shortcut;
    private static readonly (AdapterInfo Info, string? Url)[] Builtins =
    [
        (new("chatgpt-web", "openai", "ChatGPT · Web", Web), "https://chatgpt.com/"),
        (new("codex-web", "openai", "Codex · Web", Web), "https://chatgpt.com/codex"),
        (new("gemini-web", "google", "Gemini · Web", Web), "https://gemini.google.com/"),
        (new("claude-web", "anthropic", "Claude · Web", Web), "https://claude.ai/"),
        (new("grok-web", "xai", "Grok · Web", Web), "https://grok.com/"),
        (new("custom-web", "custom", "Custom · Web", Web), null),
        (new("codex-cli", "openai", "Codex · CLI", Cli | Capability.SeparateProfile | Capability.Identity | Capability.Quota), null),
        (new("claude-cli", "anthropic", "Claude Code · CLI", Cli | Capability.SeparateProfile), null),
        (new("gemini-cli", "google", "Gemini · CLI", Cli | Capability.SeparateProfile), null),
        (new("custom-cli", "custom", "Custom · CLI (trusted executable)", Cli), null),
        (new("vscode", "microsoft", "VS Code · Desktop", Desktop | Capability.SeparateProfile | Capability.Parallel | Capability.GracefulClose), null),
        (new("custom-desktop", "custom", "Custom · Desktop (trusted executable)", Desktop | Capability.GracefulClose), null),
        (new("codex-desktop", "openai", "Codex Desktop · isolation unavailable", Capability.None), null),
        (new("antigravity", "google", "Antigravity · isolation unavailable", Capability.None), null)
    ];

    public static IReadOnlyList<Provider> Providers { get; } =
    [
        new("openai", "OpenAI"), new("google", "Google"), new("anthropic", "Anthropic"),
        new("xai", "xAI"), new("microsoft", "Microsoft"), new("custom", "Custom")
    ];

    public IReadOnlyList<AdapterInfo> List() => Builtins.Select(x => x.Info).Concat(Extensions()
        .Select(x => new AdapterInfo(x.Id, "custom", x.Name, Web))).ToArray();
    public AdapterInfo Get(string id) => List().FirstOrDefault(x => x.Id == id) ??
        throw new InputException("The seat's adapter is unavailable.");

    public void Validate(Seat seat)
    {
        Rules.ValidateSeat(seat);
        var info = Get(seat.Adapter);
        if (info.Provider != seat.Provider) throw new InputException("The adapter and seat provider must match.");
        if (seat.WorkingDirectory is { Length: > 0 } directory) RuntimePaths.Inspect(directory);
        if (seat.Executable is { Length: > 0 } exe) ValidateExecutable(exe, CommandNames(seat.Adapter, info.Capabilities));
        if (seat.Adapter == "custom-web") Rules.Https(seat.Url ?? "");
        if (seat.Arguments.Length > 0 && seat.Adapter is not ("custom-cli" or "custom-desktop"))
            throw new InputException("Extra arguments are only available for trusted custom executables.");
    }

    public LaunchPlan Plan(Seat seat, bool telemetry = false)
    {
        Validate(seat);
        var info = Get(seat.Adapter);
        if (info.Capabilities == Capability.None) throw new InputException("Independent launch is unavailable for this adapter.");
        var home = paths.SeatDirectory(seat.Id, "home");
        var work = telemetry ? home : seat.WorkingDirectory ?? paths.SeatDirectory(seat.Id, "workspace");
        work = RuntimePaths.Absolute(work);
        RuntimePaths.Inspect(work);
        if (!Directory.Exists(work)) throw new InputException("The working directory is missing.");
        var executable = seat.Executable is { Length: > 0 } explicitPath
            ? ValidateExecutable(explicitPath, CommandNames(seat.Adapter, info.Capabilities))
            : Discover(seat.Adapter, info.Capabilities);
        var environment = ChildEnvironment();
        if (info.Capabilities.HasFlag(Capability.Web))
        {
            var url = Builtins.FirstOrDefault(x => x.Info.Id == seat.Adapter).Url ??
                Extensions().FirstOrDefault(x => x.Id == seat.Adapter)?.Website ?? seat.Url ?? "";
            var profile = paths.At("seats", seat.Id.ToString("N"), "browser-profile.json");
            if (File.Exists(profile))
            {
                var owner = RuntimePaths.ReadJson<BrowserProfile>(profile, 4096);
                if (!StringComparer.OrdinalIgnoreCase.Equals(executable, owner.Executable))
                    throw new InputException("This profile belongs to another browser installation. Choose that executable or create a new seat.");
            }
            else RuntimePaths.WriteJson(profile, new BrowserProfile(executable), overwrite: false);
            var browserDirectory = paths.BrowserDirectory(seat.Id);
            Directory.CreateDirectory(browserDirectory);
            RuntimePaths.Inspect(browserDirectory);
            return new(executable, work, [
                $"--user-data-dir={browserDirectory}",
                $"--app={Rules.Https(url).AbsoluteUri}", "--no-first-run"
            ], environment, false);
        }
        switch (seat.Adapter)
        {
            case "codex-cli":
                environment["CODEX_HOME"] = home;
                return new(executable, work, telemetry
                    ? ["-c", "cli_auth_credentials_store=\"file\"", "app-server"]
                    : ["-c", "cli_auth_credentials_store=\"file\""], environment, !telemetry);
            case "claude-cli":
                environment["CLAUDE_CONFIG_DIR"] = home;
                break;
            case "gemini-cli":
                environment["GEMINI_CLI_HOME"] = home;
                break;
            case "vscode":
                if (Directory.Exists(Path.Combine(Path.GetDirectoryName(executable)!, "data")))
                    throw new InputException("VS Code Portable overrides the isolated data directory. Select a standard installation.");
                return new(executable, work, [
                    "--user-data-dir", paths.SeatDirectory(seat.Id, "ide"),
                    "--extensions-dir", paths.SeatDirectory(seat.Id, "extensions"), "--new-window", work
                ], environment, false);
        }
        return new(executable, work, seat.Arguments, environment, info.Capabilities.HasFlag(Capability.Cli));
    }

    public LaunchPlan PlanCodexSignIn(Seat seat, bool deviceCode)
    {
        if (seat.Adapter != "codex-cli") throw new InputException("Sign in using the seat application.");
        var plan = Plan(seat, telemetry: true);
        return plan with
        {
            Arguments = deviceCode
                ? ["-c", "cli_auth_credentials_store=\"file\"", "login", "--device-auth"]
                : ["-c", "cli_auth_credentials_store=\"file\"", "login"],
            NewConsole = true
        };
    }

    private static Dictionary<string,string> ChildEnvironment()
    {
        var environment = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string[] inherited = ["SystemRoot", "WINDIR", "SystemDrive", "COMSPEC", "PATH", "PATHEXT", "TEMP", "TMP",
            "USERPROFILE", "USERNAME", "USERDOMAIN", "HOMEDRIVE", "HOMEPATH", "APPDATA", "LOCALAPPDATA",
            "PROGRAMDATA", "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432", "NUMBER_OF_PROCESSORS",
            "PROCESSOR_ARCHITECTURE", "PUBLIC", "ALLUSERSPROFILE", "WT_SESSION", "LANG"];
        foreach (var name in inherited)
            if (Environment.GetEnvironmentVariable(name) is { } value) environment[name] = value;
        return environment;
    }

    private static string[] CommandNames(string adapter, Capability capabilities) =>
        capabilities.HasFlag(Capability.Web) ? ["brave.exe", "msedge.exe", "chrome.exe"] : adapter switch
        {
            "codex-cli" => ["codex.exe"],
            "claude-cli" => ["claude.exe"],
            "gemini-cli" => ["gemini.exe"],
            "vscode" => ["Code.exe"],
            _ => []
        };

    private static string Discover(string adapter, Capability capabilities)
    {
        var names = CommandNames(adapter, capabilities);
        string[] known = [
            @"BraveSoftware\Brave-Browser\Application\brave.exe", @"Microsoft\Edge\Application\msedge.exe",
            @"Google\Chrome\Application\chrome.exe", @"Microsoft VS Code\Code.exe", @"Programs\Microsoft VS Code\Code.exe"
        ];
        string?[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)];
        foreach (var name in names)
        {
            var candidates = known.Where(x => Path.GetFileName(x).Equals(name, StringComparison.OrdinalIgnoreCase))
                .SelectMany(relative => roots.Where(x => !string.IsNullOrWhiteSpace(x)).Select(root => Path.Combine(root!, relative)))
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
                    .Select(root => root.Trim().Trim('"')).Where(Path.IsPathFullyQualified).Select(root => Path.Combine(root, name)));
            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate)) continue;
                try { return ValidateExecutable(candidate, names); }
                catch (InputException) { }
            }
        }
        throw new InputException("No supported native executable was found. Select its installed .exe explicitly.");
    }

    private static string ValidateExecutable(string candidate, string[] names)
    {
        var full = RuntimePaths.Absolute(candidate);
        RuntimePaths.Inspect(full);
        if (!Path.GetExtension(full).Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            (names.Length > 0 && !names.Contains(Path.GetFileName(full), StringComparer.OrdinalIgnoreCase)) ||
            !File.Exists(full))
            throw new InputException("Select an existing native executable supported by this adapter.");
        return full;
    }

    public ExtensionManifest ImportExtension(string path)
    {
        var manifest = RuntimePaths.ReadJson<ExtensionManifest>(path, 16384);
        ValidateExtension(manifest);
        paths.DirectoryAt("extensions");
        RuntimePaths.WriteJson(paths.At("extensions", manifest.Id + ".json"), manifest);
        return manifest;
    }

    public IReadOnlyList<ExtensionManifest> Extensions()
    {
        var folder = paths.At("extensions");
        if (!Directory.Exists(folder)) return [];
        var manifests = new List<ExtensionManifest>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json").Take(100))
        {
            try
            {
                var manifest = RuntimePaths.ReadJson<ExtensionManifest>(file, 16384);
                ValidateExtension(manifest);
                if (Path.GetFileName(file).Equals(manifest.Id + ".json", StringComparison.OrdinalIgnoreCase)) manifests.Add(manifest);
            }
            catch (Exception e) when (e is System.Text.Json.JsonException or IOException or InputException or UnauthorizedAccessException) { }
        }
        return manifests;
    }

    private static void ValidateExtension(ExtensionManifest item)
    {
        if (item.Id is null || !Rules.Identifier(item.Id) || !item.Id.StartsWith("ext-", StringComparison.Ordinal) ||
            item.Name is null || item.Website is null)
            throw new InputException("Web manifests require an ext- identifier, a display name and an HTTPS website.");
        Rules.Text(item.Name, 60);
        Rules.Https(item.Website);
    }
}
