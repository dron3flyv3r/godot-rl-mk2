using System;
using System.Collections.Generic;
using System.Text;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The learner side of one trial: listens, starts the layout's workers as <see cref="ProcessRole.Calibrate"/> processes
/// through the launcher, admits each one that says a valid <c>Hello</c> and welcomes them all at once when the last one
/// joined (so their probes and measuring windows line up, and a slow start does not overlap another worker's
/// measurement), collects their <see cref="TrialReport"/>s and adds up their speeds. Admission is the shared
/// <c>AdmissionGate</c> the learner uses, and it beats every admitted worker as the learner does. Ends the trial when every worker reported, or fails it when one is refused, cannot join, goes
/// quiet or exits first. Afterwards it stops the workers and waits (up to <see cref="CalibrationSettings.ExitGrace"/>,
/// then kills) so the next trial starts on a quiet machine. Never blocks: <see cref="Poll"/> once per tick.
/// </summary>
public sealed class TrialHost : IDisposable
{
    const int KeptOutputLines = 6;

    enum Stage { Running, Draining, Done }

    readonly WorkerLayout _layout;
    readonly CalibrationSettings _settings;
    readonly TimeProvider _clock;
    readonly AdmissionGate _gate;
    readonly Heartbeats _beat;
    readonly string _runId;
    readonly Action<int, string>? _output;
    readonly IChannelListener _listener;
    readonly List<Peer> _peers = new();
    readonly Dictionary<int, IWorkerProcess> _processes = new();
    readonly Dictionary<int, TrialReport> _reports = new();
    readonly Queue<string> _recentOutput = new();
    readonly WireBuffer _buffer = new();
    readonly long _startedAt;
    long _drainStartedAt;
    Stage _stage = Stage.Running;
    bool _welcomed;
    string? _failure;

    public TrialHost(WorkerLayout layout, ITransport transport, IWorkerLauncher launcher, CalibrationSettings settings, string buildId,
        string token, string runId, TimeProvider? clock = null, Action<int, string>? output = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.NeedsRendering && !launcher.CanRender) throw new InvalidOperationException("This launcher cannot start workers that render.");
        _layout = layout;
        _settings = settings;
        _gate = new AdmissionGate(token, buildId);
        _runId = runId;
        _output = output;
        _clock = clock ?? TimeProvider.System;
        _beat = Beats();
        _startedAt = _clock.GetTimestamp();
        _listener = transport.Listen(settings.Endpoint);
        try
        {
            for (int worker = 1; worker <= layout.Workers; worker++)
            {
                var args = new WorkerArgs(_listener.Endpoint, token, worker, settings.Seed + worker, layout.CopiesPerWorker, runId,
                    settings.NeedsRendering, ProcessRole.Calibrate) { Trial = settings.Terms };
                _processes[worker] = launcher.Launch(args);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public WorkerLayout Layout => _layout;
    public bool IsDone => _stage == Stage.Done;

    /// <summary>The trial's measurement; valid once <see cref="IsDone"/>. A failed trial says why in <see cref="TrialResult.Failure"/>.</summary>
    public TrialResult Result { get; private set; }

    public void Poll()
    {
        if (_stage == Stage.Done) return;
        DrainOutput();
        if (_stage == Stage.Running) Run();
        else Drain();
    }

    void Run()
    {
        Accept();
        foreach (var peer in _peers) Read(peer);
        if (_failure is null && _beat.Due()) Beat();
        _failure ??= FindProblem();
        if (_failure is not null)
        {
            BeginDrain();
            return;
        }
        if (_reports.Count == _layout.Workers) BeginDrain();
    }

    void Accept()
    {
        while (_listener.TryAccept(out var channel))
            if (channel is not null) _peers.Add(new Peer(this, channel, Beats()));
    }

    Heartbeats Beats() => new(_clock, _settings.HeartbeatInterval, _settings.HeartbeatTimeout);

    void Beat()
    {
        var beat = new Heartbeat(WorkerPhase.Collecting, 0f, 0, 0);
        foreach (var peer in _peers)
            if (peer.Worker > 0 && peer.Channel.IsOpen) peer.Channel.Send(beat, _buffer);
    }

    void Read(Peer peer)
    {
        while (_failure is null && peer.Channel.TryReceive(out var message))
        {
            peer.Heartbeats.Heard();
            try
            {
                WireDispatch.Dispatch(message, peer);
            }
            catch (WireFormatException e)
            {
                _failure = $"a trial worker sent a bad message: {e.Message}";
            }
        }
    }

    string? FindProblem()
    {
        if (_failure is not null) return _failure;
        foreach (var (worker, process) in _processes)
            if (!process.IsRunning && !_reports.ContainsKey(worker))
                return $"trial worker {worker} exited with code {process.ExitCode?.ToString() ?? "?"} before it reported{RecentOutput()}";
        foreach (var peer in _peers)
            if (!peer.Channel.IsOpen && !_reports.ContainsKey(peer.Worker))
                return $"trial worker {peer.Worker} closed its channel ({peer.Channel.CloseReason}){RecentOutput()}";
        int joined = 0;
        foreach (var peer in _peers)
            if (peer.Worker > 0) joined++;
        if (joined < _layout.Workers && _clock.GetElapsedTime(_startedAt) > _settings.JoinTimeout)
            return $"{_layout.Workers - joined} of {_layout.Workers} trial workers did not join within {_settings.JoinTimeout.TotalSeconds:0} s{RecentOutput()}";
        foreach (var peer in _peers)
            if (_welcomed && peer.Worker > 0 && !_reports.ContainsKey(peer.Worker) && peer.Heartbeats.IsSilent)
                return $"trial worker {peer.Worker} sent nothing for {_settings.HeartbeatTimeout.TotalSeconds:0} s";
        var deadline = _settings.JoinTimeout + _settings.IsolationTime + _settings.Warmup + _settings.Measure + _settings.ReportGrace;
        return _clock.GetElapsedTime(_startedAt) > deadline ? $"the trial did not report within {deadline.TotalSeconds:0} s" : null;
    }

    void BeginDrain()
    {
        Result = _failure is not null ? TrialResult.Failing(_layout, _failure) : Combine();
        foreach (var peer in _peers) peer.Channel.Send(new Stop(StopReason.Calibrated, ""), _buffer);
        _stage = Stage.Draining;
        _drainStartedAt = _clock.GetTimestamp();
    }

    TrialResult Combine()
    {
        float steps = 0f;
        int agents = 0;
        foreach (var report in _reports.Values)
        {
            steps += report.StepsPerSecond;
            agents = Math.Max(agents, report.Agents);
        }
        var trace = _reports.TryGetValue(IsolationJudge.TracedWorker, out var traced) ? traced.Trace : null;
        return new TrialResult(_layout, steps, Math.Max(1, agents / _layout.CopiesPerWorker), trace, null);
    }

    void Drain()
    {
        bool anyRunning = false;
        foreach (var process in _processes.Values)
            anyRunning |= process.IsRunning;
        if (anyRunning && _clock.GetElapsedTime(_drainStartedAt) <= _settings.ExitGrace) return;
        Dispose();
        _stage = Stage.Done;
    }

    void DrainOutput()
    {
        foreach (var (worker, process) in _processes)
            while (process.TryReadLine(out string line))
            {
                _output?.Invoke(worker, line);
                if (_recentOutput.Count == KeptOutputLines) _recentOutput.Dequeue();
                _recentOutput.Enqueue($"worker {worker}: {line}");
            }
    }

    string RecentOutput()
    {
        if (_recentOutput.Count == 0) return "";
        var text = new StringBuilder(" (last output: ");
        text.AppendJoin(" | ", _recentOutput).Append(')');
        return text.ToString();
    }

    public void Dispose()
    {
        foreach (var peer in _peers) peer.Channel.Dispose();
        _peers.Clear();
        _listener.Dispose();
        foreach (var process in _processes.Values)
        {
            if (process.IsRunning) process.Kill();
            process.Dispose();
        }
        _processes.Clear();
        _stage = Stage.Done;
    }

    /// <summary>A trial worker's end of the host: its channel, its id once welcomed, and when it was last heard.</summary>
    sealed class Peer(TrialHost host, IMessageChannel channel, Heartbeats heartbeats) : WireHandler
    {
        public IMessageChannel Channel { get; } = channel;
        public Heartbeats Heartbeats { get; } = heartbeats;
        /// <summary>0 until welcomed.</summary>
        public int Worker { get; private set; }

        public override void On(in Hello message)
        {
            if (Worker > 0) Unexpected(Hello.Id);
            if (host.Refusal(this, message) is { } refusal)
            {
                Channel.Send(refusal, host._buffer);
                Channel.Dispose();
                host._failure ??= $"trial worker {message.Worker} was refused: {refusal.Text}{host.RecentOutput()}";
                return;
            }
            Worker = message.Worker;
            host.WelcomeOnceAllJoined();
        }

        public override void On(in Heartbeat message) { }

        public override void On(in Fragment message)
        {
            if (Worker > 0 && TrialReport.TryRead(message, out var report)) host._reports[Worker] = report;
        }
    }

    /// <summary>The shared gate first, then this trial's own rule: one channel per worker id.</summary>
    Refused? Refusal(Peer peer, in Hello hello)
    {
        if (_gate.Check(hello, _layout.Workers) is { } refusal) return refusal;
        foreach (var other in _peers)
            if (other != peer && other.Worker == hello.Worker) return new Refused(RefuseReason.Other, $"worker {hello.Worker} already joined");
        return null;
    }

    /// <summary>Welcomes every worker in the same tick, once the last one said its <c>Hello</c>; until then they hear only beats.</summary>
    void WelcomeOnceAllJoined()
    {
        int joined = 0;
        foreach (var peer in _peers)
            if (peer.Worker > 0) joined++;
        if (joined < _layout.Workers) return;
        _welcomed = true;
        foreach (var peer in _peers)
        {
            if (peer.Worker == 0) continue;
            peer.Heartbeats.Heard();
            peer.Channel.Send(new Welcome(_runId, _settings.Seed + peer.Worker, _layout.CopiesPerWorker, default), _buffer);
        }
    }
}
