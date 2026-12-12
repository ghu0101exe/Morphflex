using System.IO;
using System.Text.Json;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.App;

internal static class DashboardRuntime
{
    private sealed record Selection(string Root);

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Morphflex");
    private static string FilePath => Path.Combine(Folder, "dashboard-runtime.json");

    public static string? PreferredRoot()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MORPHFLEX_ROOT")) || !File.Exists(FilePath))
            return null;
        try { return RuntimePaths.Absolute(RuntimePaths.ReadJson<Selection>(FilePath, 4096).Root); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InputException)
        {
            return null;
        }
    }

    public static void Save(string root)
    {
        RuntimePaths.Inspect(Folder);
        Directory.CreateDirectory(Folder);
        RuntimePaths.WriteJson(FilePath, new Selection(root));
    }
}
