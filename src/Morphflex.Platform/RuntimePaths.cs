using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class RuntimePaths
{
    private static readonly SecurityIdentifier SystemUser = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private readonly string scope;

    public RuntimePaths(string? root = null)
    {
        Root = Absolute(root ?? Environment.GetEnvironmentVariable("MORPHFLEX_ROOT") ?? DefaultRoot());
        if (Root == Path.GetPathRoot(Root) || new DriveInfo(Path.GetPathRoot(Root)!).DriveType != DriveType.Fixed)
            throw new InputException("Choose a dedicated folder on a fixed local drive.");
        var me = WindowsIdentity.GetCurrent().User ?? throw new InputException("Windows user identity is unavailable.");
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(true, false);
        foreach (var identity in new[] { me, SystemUser, Administrators })
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
                InheritanceFlags.ObjectInherit | InheritanceFlags.ContainerInherit, PropagationFlags.None, AccessControlType.Allow));
        Inspect(Root);
        if (!Directory.Exists(Root))
        {
            var parent = Path.GetDirectoryName(Root)!;
            if (!Directory.Exists(parent)) throw new InputException("Create the runtime folder's parent first.");
            FileSystemAclExtensions.CreateDirectory(security, Root);
        }
        Inspect(Root);
        var actual = new DirectoryInfo(Root).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
        var owner = actual.GetOwner(typeof(SecurityIdentifier));
        if (!me.Equals(owner) && !Administrators.Equals(owner))
            throw new InputException("Choose a runtime folder owned by your Windows user.");
        foreach (FileSystemAccessRule rule in actual.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (rule.AccessControlType == AccessControlType.Allow && !me.Equals(rule.IdentityReference)
                && !SystemUser.Equals(rule.IdentityReference) && !Administrators.Equals(rule.IdentityReference))
                throw new InputException("Use a new runtime folder so MORPHFLEX can assign private permissions.");
        scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Root.ToUpperInvariant())))[..24];
    }

    public string Root { get; }
    public string RuntimeScope => scope;

    private static string DefaultRoot()
    {
        const string installedData = @"D:\Morphflex_Data";
        if (Directory.Exists(installedData)) return Path.Combine(installedData, "runtime");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MorphflexRuntime");
    }

    public string At(params string[] parts)
    {
        var path = Root;
        foreach (var part in parts)
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InputException("Invalid managed path component.");
            path = Path.Combine(path, part);
        }
        Inspect(path);
        return path;
    }

    public string DirectoryAt(params string[] parts)
    {
        var path = At(parts);
        Directory.CreateDirectory(path);
        Inspect(path);
        return path;
    }

    public string SeatDirectory(Guid seatId, params string[] parts) =>
        DirectoryAt(["seats", seatId.ToString("N"), .. parts]);

    public string BrowserDirectory(Guid seatId)
    {
        // Keep installed profiles in place. Chromium can include the directory leaf in its Windows identity.
        string legacy = At("seats", seatId.ToString("N"), "browser");
        return Directory.Exists(legacy) ? legacy : At("seats", seatId.ToString("N"), $"mf-{seatId:N}");
    }

    public string JobName(Guid session) => $"Local\\Morphflex.Job.{scope}.{session:N}";

    public T Locked<T>(Func<T> work, CancellationToken cancellation = default)
    {
        using var mutex = new Mutex(false, $"Local\\Morphflex.Mutate.{scope}");
        var acquired = false;
        try
        {
            for (var attempt = 0; attempt < 100 && !acquired; attempt++)
            {
                cancellation.ThrowIfCancellationRequested();
                try { acquired = mutex.WaitOne(100); }
                catch (AbandonedMutexException) { acquired = true; }
            }
            if (!acquired) throw new InputException("Another MORPHFLEX operation is busy. Try again.");
            return work();
        }
        finally { if (acquired) mutex.ReleaseMutex(); }
    }

    public static string Absolute(string path)
    {
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' ||
            (path[2] != '\\' && path[2] != '/') || path[2..].Contains(':') || path.Any(char.IsControl))
            throw new InputException("Use a fully qualified local Windows path.");
        foreach (var segment in path[3..].Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
            if (segment.EndsWith('.') || segment.EndsWith(' ') || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InputException("Use a normalized Windows path without traversal segments.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    public static void Inspect(string path)
    {
        var current = Absolute(path);
        while (current is not null)
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InputException("Reparse points are blocked on protected paths.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            current = Path.GetDirectoryName(current);
        }
    }

    public static void Atomic(string path, ReadOnlySpan<byte> bytes, bool overwrite = true)
    {
        Inspect(path);
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".morphflex-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(true);
            }
            Inspect(path);
            File.Move(temporary, path, overwrite);
        }
        finally { File.Delete(temporary); }
    }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 24 };
    public static void WriteJson<T>(string path, T data, bool overwrite = true) =>
        Atomic(path, JsonSerializer.SerializeToUtf8Bytes(data, Json), overwrite);

    public static T ReadJson<T>(string path, int limit)
    {
        Inspect(path);
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > limit) throw new InputException("The file exceeds the allowed size.");
        return JsonSerializer.Deserialize<T>(file, Json) ?? throw new InputException("The file has no valid data.");
    }
}
