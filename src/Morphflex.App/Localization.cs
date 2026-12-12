using System.Text.Json;
using System.Windows;

namespace Morphflex.App;

internal static class Localization
{
    private static readonly IReadOnlyDictionary<string, string> English = Read("en");
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Vietnamese = new(() => Read("vi"));
    private static IReadOnlyDictionary<string, string> current = English;
    private static bool resourcesAssigned;

    public static string Get(string key) => current.TryGetValue(key, out var translated) ? translated :
        English.TryGetValue(key, out var fallback) ? fallback : key;

    public static bool Set(string language)
    {
        var next = language == "vi" ? Vietnamese.Value : English;
        if (resourcesAssigned && ReferenceEquals(current, next)) return false;
        current = next;
        foreach (var pair in English) Application.Current.Resources[pair.Key] = Get(pair.Key);
        resourcesAssigned = true;
        return true;
    }

    private static Dictionary<string, string> Read(string language)
    {
        using var file = typeof(Localization).Assembly.GetManifestResourceStream($"Morphflex.Strings.{language}.json")
            ?? throw new InvalidOperationException("Localization resources are missing.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }
}
