using System.Text.RegularExpressions;

namespace Morphflex.Core;

public sealed class InputException(string message) : Exception(message);

public static partial class Rules
{
    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9_-]{0,23}$", RegexOptions.CultureInvariant)]
    private static partial Regex AliasPattern();
    [GeneratedRegex(@"^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();
    [GeneratedRegex(@"^[a-zA-Z0-9]{1,4}$", RegexOptions.CultureInvariant)]
    private static partial Regex BadgePattern();
    [GeneratedRegex(@"^[a-z][a-z0-9-]{0,39}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierPattern();

    public static bool Identifier(string value) => IdentifierPattern().IsMatch(value);

    public static void ValidateSeat(Seat seat)
    {
        if (seat.Id == Guid.Empty || !AliasPattern().IsMatch(seat.Alias) ||
            !BadgePattern().IsMatch(seat.Badge) || !ColorPattern().IsMatch(seat.BadgeColor))
            throw new InputException("Use a unique 1–24 character alias, a 1–4 character badge, and a #RRGGBB color.");
        if (!Identifier(seat.Provider) || !Identifier(seat.Adapter))
            throw new InputException("Invalid provider or adapter identifier.");
        Text(seat.Name, 100);
        if (seat.Tags.Length > 20 || seat.Arguments.Length > 32)
            throw new InputException("Use up to 20 tags and 32 arguments.");
        foreach (var tag in seat.Tags) Text(tag, 48);
        foreach (var argument in seat.Arguments) Text(argument, 1024, allowEmpty: true);
        if (seat.Appearance is { } appearance &&
            ((appearance.Border is { } border && !ColorPattern().IsMatch(border)) ||
             (appearance.Accent is { } accent && !ColorPattern().IsMatch(accent)) ||
             (appearance.IconKey is { } key && (key.Length != 64 || !key.All(char.IsAsciiHexDigit)))))
            throw new InputException("Choose valid appearance colors and an imported icon.");
    }

    public static string Text(string value, int max, bool allowEmpty = false)
    {
        if (value.Length > max || (!allowEmpty && string.IsNullOrWhiteSpace(value)) || value.Any(char.IsControl))
            throw new InputException("Check required text, length limits, and control characters.");
        return value.Trim();
    }

    public static Uri Https(string url)
    {
        if (url.Length > 2048 || url.Any(char.IsControl) || url.Contains('\\') ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length != 0 || uri.HostNameType != UriHostNameType.Dns ||
            !uri.IsDefaultPort || uri.IsLoopback || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InputException("Enter an HTTPS service URL without credentials, query, fragment, or custom port.");
        return uri;
    }

    public static bool SameIdentity(Account a, Account b)
    {
        if (!StringComparer.Ordinal.Equals(a.Provider, b.Provider)) return false;
        if (!string.IsNullOrWhiteSpace(a.Subject) && !string.IsNullOrWhiteSpace(b.Subject))
            return StringComparer.Ordinal.Equals(a.Subject, b.Subject);
        return a.State == AccountState.Authenticated && b.State == AccountState.Authenticated &&
            !string.IsNullOrWhiteSpace(a.Email) &&
            StringComparer.OrdinalIgnoreCase.Equals(a.Email.Trim(), b.Email?.Trim());
    }

    public static void ValidateQuota(QuotaBucket quota)
    {
        if (quota.Id == Guid.Empty || quota.AccountId == Guid.Empty || quota.Used is < 0 or > 100 ||
            !Enum.IsDefined(quota.Source))
            throw new InputException("Enter a percentage between 0 and 100 or leave it unknown.");
        Text(quota.Product, 128);
        Text(quota.Window, 128);
    }
}
