namespace Morphflex.Core;

public static class FleetState
{
    public static bool IsActive(Session? session) => session?.State is
        SessionState.Launching or SessionState.Running or SessionState.Stopping or SessionState.Unknown;

    public static TraySeatState Resolve(Seat seat, Session? last, AdapterInfo? adapter) => last?.State switch
    {
        SessionState.Running => TraySeatState.Running,
        SessionState.Launching => TraySeatState.Launching,
        SessionState.Stopping => TraySeatState.Stopping,
        SessionState.Unknown => TraySeatState.Unknown,
        _ when adapter is null or { Capabilities: Capability.None } => TraySeatState.Unavailable,
        SessionState.Failed => TraySeatState.Failed,
        _ when seat.Authentication?.State is AccountState.SignedOut or AccountState.ReauthenticationRequired =>
            TraySeatState.AuthenticationRequired,
        _ => TraySeatState.Standby
    };

    public static (int Registered, int Running, int Standby, int Other) Count(IEnumerable<TraySeatState> states)
    {
        int running = 0, standby = 0, other = 0;
        foreach (var state in states)
        {
            if (state == TraySeatState.Running) running++;
            else if (state == TraySeatState.Standby) standby++;
            else other++;
        }
        return (running + standby + other, running, standby, other);
    }
}
