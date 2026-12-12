using System.Text.Json;
using Morphflex.Core;
using Morphflex.Platform;

namespace Morphflex.TrayBridge;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        string? root;
        switch (args)
        {
            case []: root = null; break;
            case ["--root", var path]: root = path; break;
            default: return 64;
        }

        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(65));
        TrayResponse result;
        try
        {
            result = await Task.Run(() => Execute(input, root, timeout.Token)).WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) { result = Failure("operation-timeout"); }
        try
        {
            await Task.Run(async () =>
            {
                try { await TrayWire.WriteAsync(output, result, TrayWire.ResponseLimit); }
                catch (InvalidDataException)
                {
                    await TrayWire.WriteAsync(output, Failure("response-too-large"), TrayWire.ResponseLimit);
                }
            }).WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is IOException or TimeoutException) { return 1; }
        return 0;
    }

    private static async Task<TrayResponse> Execute(Stream input, string? root, CancellationToken cancellation)
    {
        TrayRequest request;
        try { request = await TrayWire.ReadAsync<TrayRequest>(input, TrayWire.RequestLimit, cancellation); }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or EndOfStreamException)
        {
            return Failure("bad-frame");
        }
        catch (IOException) { return Failure("bad-frame"); }

        if (request.Version != TrayWire.Version) return Failure("unsupported-version");
        if (!Valid(request)) return Failure("bad-request");
        TrayFleetService fleet;
        try
        {
            var paths = new RuntimePaths(root);
            fleet = new TrayFleetService(new RegistryStore(paths), new Adapters(paths));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InputException)
        {
            return Failure("runtime-unavailable");
        }

        try
        {
            object result = request.Operation switch
            {
                "snapshot" => fleet.Snapshot(request.IncludeResources ?? false, cancellation),
                "refresh" => await fleet.RefreshAsync(cancellation),
                "previewHibernate" => fleet.PreviewHibernate(cancellation),
                "activationTarget" => fleet.ActivationTarget(request.Target!, cancellation),
                "hibernate" => await fleet.HibernateAsync(request.Reviewed!, cancellation),
                "setPreferences" => fleet.UpdatePreferences(request.Preferences!, cancellation),
                _ => throw new InvalidOperationException("Invalid bridge operation.")
            };
            return new(TrayWire.Version, true, result);
        }
        catch (InputException) { return Failure("operation-unavailable"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return Failure("operation-failed");
        }
    }

    private static bool Valid(TrayRequest request) => request switch
    {
        { Operation: "snapshot", Reviewed: null, Preferences: null, Target: null } => true,
        { Operation: "refresh" or "previewHibernate", IncludeResources: null, Reviewed: null, Preferences: null, Target: null } => true,
        { Operation: "activationTarget", IncludeResources: null, Reviewed: null, Preferences: null, Target: { } target } =>
            target.SeatId != Guid.Empty && target.SessionId != Guid.Empty,
        { Operation: "hibernate", IncludeResources: null, Preferences: null, Target: null, Reviewed: { Length: >= 1 and <= 100 } reviewed } =>
            reviewed.All(x => x is not null && x.SeatId != Guid.Empty && x.SessionId != Guid.Empty) &&
            reviewed.Select(x => x.SeatId).Distinct().Count() == reviewed.Length,
        { Operation: "setPreferences", IncludeResources: null, Reviewed: null, Target: null, Preferences: { } preferences } =>
            preferences.PrivacyMode.HasValue || preferences.CloseBehavior.HasValue || preferences.StartAtSignIn.HasValue || preferences.Mode.HasValue,
        _ => false
    };

    private static TrayResponse Failure(string error) => new(TrayWire.Version, false, Error: error);
}
