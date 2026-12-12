using System.Text.Json;
using System.Windows;

namespace Morphflex.App;

internal static class Localization
{
    private static readonly IReadOnlyDictionary<string, string> English = Read("en");
    private static readonly IReadOnlyDictionary<string, string> Vietnamese = Read("vi");
    private static IReadOnlyDictionary<string, string> current = English;

    public static string Get(string key) => current.TryGetValue(key, out var translated) ? translated :
        English.TryGetValue(key, out var fallback) ? fallback : key;

    public static void Set(string language)
    {
        current = language == "vi" ? Vietnamese : English;
        foreach (var pair in English) Application.Current.Resources[pair.Key] = Get(pair.Key);
    }

    private static Dictionary<string, string> Read(string language)
    {
        using var file = typeof(Localization).Assembly.GetManifestResourceStream($"Morphflex.Strings.{language}.json")
            ?? throw new InvalidOperationException("Localization resources are missing.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }
}
