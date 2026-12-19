using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The worker side of a calibration trial (a process with <see cref="ProcessRole.Calibrate"/>): connects to the learner's
/// trial host at its first poll, says <c>Hello</c>, waits for <c>Welcome</c> and for the route's isolation probe
/// (<see cref="ICopyProbe"/>) to finish, then takes steps with the real policy while it measures its speed
/// (<see cref="TrialRun"/>), reports once (<see cref="TrialReport"/>, with the probe's trace from
/// <see cref="IsolationJudge.TracedWorker"/>) and waits to be stopped. Sends a heartbeat each interval so the host knows it
/// is alive. The connection (handshake, refusal, stop, silence, exit codes) is the shared <c>ClientLink</c>, the same a
/// run's <see cref="WorkerClient"/> uses. Never blocks: <see cref="Poll"/> once per tick.
/// </summary>
public sealed class TrialWorker : IDisposable
{
    readonly TimeProvider _clock;
    readonly TrialRun _run;
    readonly CalibrationSettings _settings;
    readonly ClientLink _link;
    readonly long _startedAt;
    double _welcomedAt = double.NaN;
    bool _reported;

    public TrialWorker(ITransport transport, WorkerArgs args, string buildId, CalibrationSettings settings, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(settings);
        if (args.Role != ProcessRole.Calibrate) throw new ArgumentException($"A trial worker's role is Calibrate, not {args.Role}.", nameof(args));
        Args = args;
        _settings = settings;
        _clock = clock ?? TimeProvider.System;
        _run = new TrialRun(settings.Warmup, settings.Measure);
        _startedAt = _clock.GetTimestamp();
        _link = new ClientLink(transport, args, buildId, settings.HeartbeatInterval, settings.HeartbeatTimeout, _clock);
    }

    public WorkerArgs Args { get; }
    public CalibrationSettings Settings => _settings;
    /// <summary>Set when the trial is over for this worker (<see cref="WorkerExitCode"/>); null while it goes on.</summary>
    public int? ExitCode => _link.ExitCode;
    /// <summary>Why it ended other than by being stopped; empty otherwise.</summary>
    public string Failure => _link.ExitCode is null or WorkerExitCode.Stopped ? "" : _link.ExitReason ?? "";
    /// <summary>True once it was welcomed: the route lets the game take steps from then on.</summary>
    public bool IsWelcomed => _link.IsWelcomed;

    /// <summary>
    /// Once per tick: reads the host's messages, measures, heartbeats, reports. <paramref name="totalSteps"/> are the steps
    /// taken in every session so far, <paramref name="agents"/> the agents it runs in all its copies. While
    /// <paramref name="probe"/> runs nothing is measured; one that runs past <see cref="CalibrationSettings.IsolationTime"/>
    /// from the welcome is stopped (a slow start does not eat into the probe's time). Without a probe (the trial runs none)
    /// it measures from the welcome.
    /// </summary>
    public void Poll(long totalSteps, int agents, ICopyProbe? probe = null)
    {
        _link.Receive();
        if (_link.ExitCode is not null || !_link.IsWelcomed) return;
        double now = _clock.GetElapsedTime(_startedAt).TotalSeconds;
        if (double.IsNaN(_welcomedAt)) _welcomedAt = now;
        if (probe is { IsDone: false })
        {
            if (now - _welcomedAt > _settings.IsolationTime.TotalSeconds) probe.Stop();
            HeartbeatIfDue(totalSteps, now);
            return;
        }
        _run.Tick(totalSteps, now);
        if (_run.IsDone && !_reported) Report(agents, probe);
        HeartbeatIfDue(totalSteps, now);
    }

    public void Dispose() => _link.Dispose();

    void Report(int agents, ICopyProbe? probe)
    {
        var trace = Args.Worker == IsolationJudge.TracedWorker ? probe?.Trace : null;
        var report = new TrialReport(_run.StepsPerSecond, agents, Args.Copies, trace);
        _link.Send(report.ToFragment(new WireBuffer(64)));
        _reported = true;
    }

    void HeartbeatIfDue(long totalSteps, double now)
    {
        if (_link.BeatDue())
            _link.Send(new Heartbeat(_reported ? WorkerPhase.Waiting : WorkerPhase.Collecting, _run.Current(totalSteps, now), 0, Args.Copies));
    }
}
