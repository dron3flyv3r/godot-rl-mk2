using System;
using System.Collections.Generic;
using System.Text;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The learner side of one trial: listens, starts the layout's workers as <see cref="ProcessRole.Calibrate"/> processes
/// through the launcher, welcomes each one that says a valid <c>Hello</c>, collects their <see cref="TrialReport"/>s and
/// adds up their speeds. Ends the trial when every worker reported, or fails it when one cannot join, goes quiet or exits
/// first. Afterwards it stops the workers and waits (up to <see cref="CalibrationSettings.ExitGrace"/>, then kills) so the
/// next trial starts on a quiet machine. Never blocks: <see cref="Poll"/> once per tick.
/// </summary>
public sealed class TrialHost : IDisposable
{
    const int KeptOutputLines = 6;

    enum Stage { Running, Draining, Done }

    readonly WorkerLayout _layout;
    readonly CalibrationSettings _settings;
    readonly TimeProvider _clock;
    readonly string _buildId;
    readonly string _token;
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
        _buildId = buildId;
        _token = token;
        _runId = runId;
        _output = output;
        _clock = clock ?? TimeProvider.System;
        _startedAt = _clock.GetTimestamp();
        _listener = transport.Listen(settings.Endpoint);
        try
        {
            for (int worker = 1; worker <= layout.Workers; worker++)
            {
                var args = new WorkerArgs(_listener.Endpoint, token, worker, settings.Seed + worker, layout.CopiesPerWorker, runId,
                    settings.NeedsRendering, ProcessRole.Calibrate);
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
            if (channel is not null) _peers.Add(new Peer(channel, _clock.GetTimestamp()));
    }

    void Read(Peer peer)
    {
        while (_failure is null && peer.Channel.TryReceive(out var message))
        {
            try
            {
                WireDispatch.Dispatch(message, new Handler(this, peer));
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
            if (peer.Worker > 0 && !_reports.ContainsKey(peer.Worker) && _clock.GetElapsedTime(peer.LastHeard) > _settings.HeartbeatTimeout)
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

    sealed class Peer(IMessageChannel channel, long joinedAt)
    {
        public IMessageChannel Channel { get; } = channel;
        public int Worker { get; set; }
        public long LastHeard { get; set; } = joinedAt;
    }

    sealed class Handler(TrialHost host, Peer peer) : WireHandler
    {
        public override void On(in Hello message)
        {
            peer.LastHeard = host._clock.GetTimestamp();
            var refusal = Refusal(message);
            if (refusal is not null)
            {
                peer.Channel.Send(refusal.Value, host._buffer);
                peer.Channel.Dispose();
                return;
            }
            peer.Worker = message.Worker;
            host.Welcome(peer);
        }

        public override void On(in Heartbeat message) => peer.LastHeard = host._clock.GetTimestamp();

        public override void On(in Fragment message)
        {
            peer.LastHeard = host._clock.GetTimestamp();
            if (peer.Worker > 0 && TrialReport.TryRead(message, out var report)) host._reports[peer.Worker] = report;
        }

        Refused? Refusal(in Hello hello)
        {
            if (hello.Protocol != WireProtocol.Version) return new Refused(RefuseReason.Protocol, $"the learner speaks protocol {WireProtocol.Version}, not {hello.Protocol}");
            if (hello.Token != host._token) return new Refused(RefuseReason.Token, "the token does not match this calibration");
            if (hello.BuildId != host._buildId) return new Refused(RefuseReason.Build, "the worker's build differs from the learner's");
            if (hello.Worker < 1 || hello.Worker > host._layout.Workers) return new Refused(RefuseReason.Full, $"there is no worker {hello.Worker} in {host._layout}");
            foreach (var other in host._peers)
                if (other != peer && other.Worker == hello.Worker) return new Refused(RefuseReason.Other, $"worker {hello.Worker} already joined");
            return null;
        }
    }

    void Welcome(Peer peer) =>
        peer.Channel.Send(new Welcome(_runId, _settings.Seed + peer.Worker, _layout.CopiesPerWorker, default), _buffer);
}
