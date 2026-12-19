using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The worker side of a calibration trial (a process with <see cref="ProcessRole.Calibrate"/>): connects to the learner's
/// trial host at its first poll, says <c>Hello</c>, waits for <c>Welcome</c>, then takes steps with the real policy while
/// it measures its speed (<see cref="TrialRun"/>), reports once (<see cref="TrialReport"/>) and waits to be stopped. Sends
/// a heartbeat each interval so the host knows it is alive. The connection (handshake, refusal, stop, silence, exit codes)
/// is the shared <c>ClientLink</c>, the same a run's <see cref="WorkerClient"/> uses. Never blocks: <see cref="Poll"/> once
/// per tick.
/// </summary>
public sealed class TrialWorker : IDisposable
{
    readonly TimeProvider _clock;
    readonly TrialRun _run;
    readonly ICopyIsolationCheck? _isolation;
    readonly ClientLink _link;
    readonly long _startedAt;
    bool _reported;

    public TrialWorker(ITransport transport, WorkerArgs args, string buildId, CalibrationSettings settings,
        ICopyIsolationCheck? isolation = null, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(settings);
        if (args.Role != ProcessRole.Calibrate) throw new ArgumentException($"A trial worker's role is Calibrate, not {args.Role}.", nameof(args));
        Args = args;
        _isolation = isolation;
        _clock = clock ?? TimeProvider.System;
        _run = new TrialRun(settings.Warmup, settings.Measure);
        _startedAt = _clock.GetTimestamp();
        _link = new ClientLink(transport, args, buildId, settings.HeartbeatInterval, settings.HeartbeatTimeout, _clock);
    }

    public WorkerArgs Args { get; }
    /// <summary>Set when the trial is over for this worker (<see cref="WorkerExitCode"/>); null while it goes on.</summary>
    public int? ExitCode => _link.ExitCode;
    /// <summary>Why it ended other than by being stopped; empty otherwise.</summary>
    public string Failure => _link.ExitCode is null or WorkerExitCode.Stopped ? "" : _link.ExitReason ?? "";
    /// <summary>True once it was welcomed: the route lets the game take steps from then on.</summary>
    public bool IsWelcomed => _link.IsWelcomed;

    /// <summary>
    /// Once per tick: reads the host's messages, measures, heartbeats, reports. <paramref name="totalSteps"/> are the steps
    /// taken in every session so far, <paramref name="agents"/> the agents it runs in all its copies.
    /// </summary>
    public void Poll(long totalSteps, int agents)
    {
        _link.Receive();
        if (_link.ExitCode is not null || !_link.IsWelcomed) return;
        double now = _clock.GetElapsedTime(_startedAt).TotalSeconds;
        _run.Tick(totalSteps, now);
        if (_run.IsDone && !_reported) Report(agents);
        if (_link.BeatDue())
            _link.Send(new Heartbeat(_reported ? WorkerPhase.Waiting : WorkerPhase.Collecting, _run.Current(totalSteps, now), 0, Args.Copies));
    }

    public void Dispose() => _link.Dispose();

    void Report(int agents)
    {
        var verdict = Args.Copies > 1 && _isolation is not null ? _isolation.Check() : IsolationVerdict.Isolated;
        var report = new TrialReport(_run.StepsPerSecond, agents, Args.Copies, verdict.Leaks, verdict.Reason);
        _link.Send(report.ToFragment(new WireBuffer(64)));
        _reported = true;
    }
}
