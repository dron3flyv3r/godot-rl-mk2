using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The worker side of a calibration trial (a process with <see cref="ProcessRole.Calibrate"/>): connects to the learner's
/// trial host, says <c>Hello</c>, waits for <c>Welcome</c> and for the route's isolation probe (<see cref="ICopyProbe"/>) to
/// finish, then takes steps with the real policy while it measures its speed (<see cref="TrialRun"/>), reports once
/// (<see cref="TrialReport"/>, with the probe's trace from <see cref="IsolationJudge.TracedWorker"/>) and waits to be
/// stopped. Sends a heartbeat each interval so the host knows it is alive. Never blocks after the connection: <see cref="Poll"/> once per tick.
/// </summary>
public sealed class TrialWorker : IDisposable
{
    readonly IMessageChannel _channel;
    readonly TimeProvider _clock;
    readonly CalibrationSettings _settings;
    readonly TrialRun _run;
    readonly WireBuffer _buffer = new();
    readonly long _startedAt;
    long _lastHeartbeat;
    bool _welcomed;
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
        _startedAt = _lastHeartbeat = _clock.GetTimestamp();
        _channel = transport.Connect(args.LearnerEndpoint);
        _channel.Send(new Hello(WireProtocol.Version, buildId, args.Token, args.Worker), _buffer);
    }

    public WorkerArgs Args { get; }
    public CalibrationSettings Settings => _settings;
    /// <summary>Set when the trial is over for this worker (<see cref="WorkerExitCode"/>); null while it goes on.</summary>
    public int? ExitCode { get; private set; }
    /// <summary>Why it ended other than by being stopped; empty otherwise.</summary>
    public string Failure { get; private set; } = "";
    /// <summary>True once it was welcomed: the route lets the game take steps from then on.</summary>
    public bool IsWelcomed => _welcomed;

    /// <summary>
    /// Once per tick: reads the host's messages, measures, heartbeats, reports. <paramref name="totalSteps"/> are the steps
    /// taken in every session so far, <paramref name="agents"/> the agents it runs in all its copies. While
    /// <paramref name="probe"/> runs nothing is measured; one that runs past <see cref="CalibrationSettings.IsolationTime"/>
    /// is stopped.
    /// </summary>
    public void Poll(long totalSteps, int agents, ICopyProbe? probe = null)
    {
        if (ExitCode is not null) return;
        Receive();
        if (ExitCode is not null) return;
        if (!_welcomed)
        {
            if (Elapsed(_startedAt) > _settings.JoinTimeout) End(WorkerExitCode.Error, "the learner did not welcome this trial worker in time");
            return;
        }
        double now = Seconds();
        if (probe is { IsDone: false })
        {
            if (Elapsed(_startedAt) > _settings.IsolationTime) probe.Stop();
            HeartbeatIfDue(totalSteps, now);
            return;
        }
        _run.Tick(totalSteps, now);
        if (_run.IsDone && !_reported) Report(agents, probe);
        HeartbeatIfDue(totalSteps, now);
    }

    void Receive()
    {
        while (ExitCode is null && _channel.TryReceive(out var message))
        {
            try
            {
                WireDispatch.Dispatch(message, new Handler(this));
            }
            catch (WireFormatException e)
            {
                End(WorkerExitCode.Error, e.Message);
            }
        }
        if (ExitCode is null && !_channel.IsOpen) End(WorkerExitCode.Error, $"the learner went away ({_channel.CloseReason})");
    }

    void Report(int agents, ICopyProbe? probe)
    {
        var trace = Args.Worker == IsolationJudge.TracedWorker ? probe?.Trace : null;
        var report = new TrialReport(_run.StepsPerSecond, agents, Args.Copies, trace);
        _channel.Send(report.ToFragment(new WireBuffer(64)), _buffer);
        _reported = true;
    }

    void HeartbeatIfDue(long totalSteps, double now)
    {
        if (Elapsed(_lastHeartbeat) < _settings.HeartbeatInterval) return;
        _lastHeartbeat = _clock.GetTimestamp();
        var phase = _reported ? WorkerPhase.Waiting : WorkerPhase.Collecting;
        _channel.Send(new Heartbeat(phase, _run.Current(totalSteps, now), 0, Args.Copies), _buffer);
    }

    void End(int code, string failure)
    {
        ExitCode = code;
        Failure = failure;
    }

    double Seconds() => _clock.GetElapsedTime(_startedAt).TotalSeconds;
    TimeSpan Elapsed(long since) => _clock.GetElapsedTime(since);

    public void Dispose() => _channel.Dispose();

    sealed class Handler(TrialWorker worker) : WireHandler
    {
        public override void On(in Welcome message) => worker._welcomed = true;

        public override void On(in Refused message) => worker.End(WorkerExitCode.Refused, $"the learner refused it: {message.Text}");

        public override void On(in Stop message) => worker.End(WorkerExitCode.Stopped, "");

        public override void On(in Heartbeat message) { }
    }
}
