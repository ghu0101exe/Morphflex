using System.ComponentModel;
using Morphflex.Core;

namespace Morphflex.Platform;

public sealed class SessionService(RegistryStore store, Adapters adapters)
{
    public Session Launch(Guid seatId, CancellationToken token = default) => LaunchCore(seatId, null, token);

    public Session SignInCodex(Guid seatId, bool deviceCode, CancellationToken token = default) =>
        LaunchCore(seatId, deviceCode, token);

    public Session LaunchCodexProject(Guid seatId, string project, bool resume, CancellationToken token = default) =>
        LaunchCore(seatId, null, token, RuntimePaths.Absolute(project), resume);

    private Session LaunchCore(Guid seatId, bool? signInDeviceCode, CancellationToken token,
        string? codingProject = null, bool resume = false) => store.Paths.Locked(() =>
    {
        var seat = store.Seat(seatId) ?? throw new InputException("Seat not found.");
        if (seat.Archived) throw new InputException("Restore the archived seat before launching.");
        if (codingProject is not null)
        {
            if (seat.Adapter != "codex-cli") throw new InputException("Choose a Codex CLI environment for local coding.");
            seat = seat with { WorkingDirectory = codingProject };
        }
        if (store.Active(seatId) is { } existing && Reconcile(existing).State is SessionState.Running or SessionState.Stopping or SessionState.Unknown)
        {
            if (signInDeviceCode.HasValue) throw new InputException("Close the seat terminal before opening a Codex sign-in session.");
            if (codingProject is not null) throw new InputException("Close or activate the existing Codex terminal before opening another project.");
            return store.Active(seatId)!;
        }

        token.ThrowIfCancellationRequested();
        using var signInCheck = seat.Adapter == "codex-cli" ? CheckBrowserSignIn(seat.Id) : null;
        var plan = signInDeviceCode is { } deviceCode ? adapters.PlanCodexSignIn(seat, deviceCode) : adapters.Plan(seat);
        if (resume) plan = plan with { Arguments = [.. plan.Arguments, "resume"] };
        var id = Guid.NewGuid();
        var session = new Session(id, seatId, seat.Adapter, plan.WorkingDirectory, SessionState.Launching,
            store.Paths.JobName(id), plan.Executable, null, null, DateTimeOffset.UtcNow);
        using var job = NativeJob.New(session.JobName);
        store.SaveSession(session);
        try
        {
            var identity = NativeJob.Start(job, plan);
            session = session with { RootPid = identity.Pid, CreationFileTime = identity.Created, State = SessionState.Running };
            store.SaveSession(session);
            store.Audit("session-launched");
            return session;
        }
        catch (Win32Exception)
        {
            if (NativeJob.Members(job).Length == 0) End(session, SessionState.Failed, "launch-failed");
            throw new InputException("Windows could not start this executable in an owned session.");
        }
    }, token);

    private FileStream CheckBrowserSignIn(Guid seatId)
    {
        try { return CodexBrowserLogin.OpenLease(store.Paths, seatId); }
        catch (IOException) { throw new InputException("Finish or cancel the seat's browser sign-in first."); }
    }

    public void Recover(CancellationToken cancellation = default) => store.Paths.Locked(() =>
    {
        foreach (var session in store.Active())
        {
            cancellation.ThrowIfCancellationRequested();
            Reconcile(session);
        }
        return 0;
    }, cancellation);

    private Session Reconcile(Session session)
    {
        try
        {
            using var job = Open(session);
            if (job is null && NativeJob.MatchesRoot(session))
            {
                session = session with { State = SessionState.Unknown, Result = "ownership-unavailable" };
                store.SaveSession(session);
                return session;
            }
            if (job is null || NativeJob.Members(job).Length == 0)
                return End(session, SessionState.Stopped, "session-exited");
            var state = session.State == SessionState.Stopping ? SessionState.Stopping : SessionState.Running;
            if (state == session.State) return session;
            session = session with { State = state };
            store.SaveSession(session);
            return session;
        }
        catch (Exception e) when (e is Win32Exception or InputException)
        {
            session = session with { State = SessionState.Unknown, Result = "ownership-unavailable" };
            store.SaveSession(session);
            return session;
        }
    }

    private NativeJob.Handle? Open(Session session)
    {
        if (!StringComparer.Ordinal.Equals(session.JobName, store.Paths.JobName(session.Id)))
            throw new InputException("Unexpected session ownership identifier.");
        return NativeJob.Open(session.JobName);
    }

    public ResourceSample? Resource(Session session)
    {
        try
        {
            using var job = Open(session);
            return job is null ? null : NativeJob.Measure(job);
        }
        catch (Exception e) when (e is Win32Exception or InputException) { return null; }
    }

    public static bool TryActivate(TrayActivationTarget target) => NativeJob.TryActivate(target);

    public TrayActivationTarget FindActivationTarget(Guid seatId, Guid sessionId, CancellationToken token = default) =>
        store.Paths.Locked(() =>
        {
            var session = store.Active(seatId);
            if (session is null || session.Id != sessionId) return new TrayActivationTarget("session-changed");
            try
            {
                using var job = Open(session);
                return job is null ? new("ownership-unavailable") : NativeJob.FindActivationTarget(job);
            }
            catch (Win32Exception) { return new("ownership-unavailable"); }
        }, token);

    public Task<StopReport> StopAsync(Guid seatId, bool reviewed, CancellationToken token = default) =>
        StopCoreAsync(seatId, reviewed, null, token);

    public Task<StopReport> StopReviewedAsync(Guid seatId, Guid sessionId, CancellationToken token = default) =>
        StopCoreAsync(seatId, true, sessionId, token);

    private async Task<StopReport> StopCoreAsync(Guid seatId, bool reviewed, Guid? expectedSessionId, CancellationToken token)
    {
        var session = store.Paths.Locked(() => store.Active(seatId), token);
        if (session is null) return new("already-stopped", null, null);
        if (expectedSessionId is { } expected && session.Id != expected)
            return new("session-changed", null, null);
        if (expectedSessionId.HasValue && session.State == SessionState.Launching)
            return new("session-busy", null, null);
        if (!reviewed) return new("activity-unknown", Resource(session), null);
        try
        {
            using var job = Open(session);
            if (job is null && NativeJob.MatchesRoot(session))
                return new("ownership-unavailable", null, null);
            if (job is null || NativeJob.Members(job).Length == 0)
            {
                FinishStop(session, true, "session-exited");
                return new("already-stopped", null, null);
            }

            var before = NativeJob.Measure(job);
            if (!adapters.Get(session.Adapter).Capabilities.HasFlag(Capability.GracefulClose))
                return new("close-in-provider", before, null);
            var sent = store.Paths.Locked(() =>
            {
                var active = store.Active(seatId);
                if (active?.Id != session.Id) return "already-stopped";
                if (active.State == SessionState.Stopping && DateTimeOffset.UtcNow - active.Changed < TimeSpan.FromSeconds(12))
                    return "already-stopping";
                if (NativeJob.CloseWindows(job) == 0) return "no-owned-window";
                store.SaveSession(active with { State = SessionState.Stopping, Changed = DateTimeOffset.UtcNow });
                return "close-sent";
            }, token);
            if (sent != "close-sent") return new(sent, before, null);

            try
            {
                for (int i = 0; i < 32; i++)
                {
                    if (NativeJob.Members(job).Length == 0)
                    {
                        FinishStop(session, true, "closed-gracefully");
                        return new("closed-gracefully", before, NativeJob.Measure(job));
                    }
                    await Task.Delay(250, token).ConfigureAwait(false);
                }
                FinishStop(session, false, "close-pending");
                return new("close-pending", before, NativeJob.Measure(job));
            }
            catch (OperationCanceledException)
            {
                FinishStop(session, false, "close-cancelled");
                throw;
            }
        }
        catch (Win32Exception) { return new("ownership-unavailable", null, null); }
    }

    private void FinishStop(Session session, bool stopped, string result) => store.Paths.Locked(() =>
    {
        if (store.Active(session.SeatId) is { } active && active.Id == session.Id)
        {
            if (stopped) End(active, SessionState.Stopped, result);
            else store.SaveSession(active with { State = SessionState.Running, Result = result, Changed = DateTimeOffset.UtcNow });
        }
        return 0;
    });

    private Session End(Session session, SessionState state, string result)
    {
        session = session with { State = state, Ended = DateTimeOffset.UtcNow, Result = result };
        store.SaveSession(session);
        store.Audit(result);
        return session;
    }
}
