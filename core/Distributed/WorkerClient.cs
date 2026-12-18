using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Peers;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The worker side of a multi-process run: connects to the learner, says <c>Hello</c>, applies <c>Welcome</c> and
/// synced values at version boundaries, links each behavior (<see cref="Link"/>), sends heartbeats and exits when told to
/// stop or when the learner goes away. Never blocks: <see cref="Poll"/> once per tick. It connects at its first poll, so
/// the settings below (set with an object initializer) are in place by then.
/// </summary>
public sealed class WorkerClient : IDisposable
{
    public static readonly DiagnosticCode LearnerLost = new("multiprocess.learner_lost", Severity.Error,
        "A worker process lost its learner (it closed, crashed, or went silent), so the worker stops.",
        "Look at the learner's own output for why it stopped; a worker never trains alone.");

    readonly ITransport _transport;
    readonly LearnerPeer _handler;
    readonly ModuleLane _lane = new();
    readonly WireBuffer _send = new();
    readonly List<WorkerBehaviorLink> _links = new();
    readonly Dictionary<ushort, WorkerBehaviorLink> _byHandle = new();
    IMessageChannel? _channel;
    Heartbeats? _beat;
    ushort _nextRequest = 1;
    long _stepsAtBeat;
    long _beatAt;

    public WorkerClient(ITransport transport, WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        _transport = transport;
        Args = args;
        Synced = new SyncedValues(ProcessRole.Worker);
        Messages = new ModuleRouter(ProcessRole.Worker, _lane);
        _handler = new LearnerPeer(this);
    }

    public WorkerArgs Args { get; }
    public SyncedValues Synced { get; }
    public ModuleRouter Messages { get; }
    /// <summary>Set when the run is over for this worker: the code it exits with (<see cref="WorkerExitCode"/>).</summary>
    public int? ExitCode { get; private set; }
    /// <summary>Why it exits, in words; null while it runs.</summary>
    public string? ExitReason { get; private set; }
    /// <summary>Why the learner stopped it, when it did.</summary>
    public StopReason? StoppedFor { get; private set; }
    public bool IsWelcomed { get; private set; }

    /// <summary>The build id its <c>Hello</c> carries; the learner refuses another than its own (<see cref="LearnerOptions.BuildId"/>).</summary>
    public string BuildId { get; init; } = "";
    /// <summary>
    /// This worker's side of a behavior's strategy, from the terms the learner sent; null: the built-in of their kind
    /// (<see cref="SyncStrategy.Of"/>). A researcher's strategy that plans fragments its own way gives its workers its own here.
    /// </summary>
    public Func<SyncTerms, SyncStrategy>? Sync { get; init; }
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>No word from the learner for this long (once welcomed) means it is gone: the worker exits with code 1.</summary>
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>This worker's side of <paramref name="session"/>'s behavior; its <c>Spec</c> goes out once welcomed.</summary>
    public WorkerBehaviorLink Link(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        foreach (var known in _links)
            if (ReferenceEquals(known.Session, session)) return known;
        var link = new WorkerBehaviorLink(this, session, _nextRequest++);
        _links.Add(link);
        if (IsWelcomed && ExitCode is null) link.SendSpec();
        return link;
    }

    /// <summary>The session ended: weights for it are ignored from now on.</summary>
    public void Unlink(TrainingSession session)
    {
        foreach (var link in _links)
            if (ReferenceEquals(link.Session, session)) link.Close();
    }

    /// <summary>Connects (the first time), reads what the learner sent, and sends a heartbeat when one is due.</summary>
    public void Poll()
    {
        if (ExitCode is not null) return;
        if (_channel is null && !Connect()) return;
        var channel = _channel!;
        while (ExitCode is null && channel.TryReceive(out var message))
        {
            _beat!.Heard();
            try
            {
                WireDispatch.Dispatch(message, _handler);
            }
            catch (WireFormatException e)
            {
                Exit(WorkerExitCode.Error, $"the learner sent a message this worker cannot read: {e.Message}");
            }
        }
        if (ExitCode is not null) return;
        if (!channel.IsOpen) Exit(WorkerExitCode.Error, "the learner closed the channel: " + (channel.CloseReason ?? "closed"));
        else if (IsWelcomed && _beat!.IsSilent) Exit(WorkerExitCode.Error, $"no word from the learner for {_beat.Silence.TotalSeconds:0} s");
        else if (IsWelcomed && _beat!.Due()) Send(new Heartbeat(Phase(), StepsPerSecond(), NewestVersion(), Args.Copies));
    }

    public void Dispose()
    {
        foreach (var link in _links) link.Close();
        _lane.Dispose();
        _channel?.Dispose();
    }

    internal void Send<T>(in T message) where T : struct, IWireMessage<T>
    {
        if (_channel is { IsOpen: true } channel && ExitCode is null) channel.Send(message, _send);
    }

    internal void OnWelcome(in Welcome welcome)
    {
        if (IsWelcomed) throw new WireFormatException("The learner welcomed this worker twice.");
        IsWelcomed = true;
        Synced.ReadAll(welcome.Synced);
        Synced.ApplyPending();
        foreach (var link in _links)
            if (!link.IsClosed) link.SendSpec();
    }

    internal void OnRefused(in Refused refused) => Exit(WorkerExitCode.Refused, $"the learner refused this worker ({refused.Reason}): {refused.Text}");

    internal void OnSpecAnswer(in SpecAnswer answer)
    {
        WorkerBehaviorLink? link = null;
        foreach (var candidate in _links)
            if (candidate.Request == answer.Request) link = candidate;
        if (link is null) throw new WireFormatException($"The learner answered spec request {answer.Request}, which this worker never sent.");
        if (!answer.Accepted)
        {
            Exit(WorkerExitCode.Refused, $"the learner refused behavior '{link.Session.Behavior}': {answer.Reason}");
            return;
        }
        link.Accepted(answer.Handle, Sync?.Invoke(answer.Sync) ?? SyncStrategy.Of(answer.Sync));
        _byHandle[answer.Handle] = link;
    }

    internal void OnWeights(in Weights weights)
    {
        if (!_byHandle.TryGetValue(weights.Handle, out var link))
            throw new WireFormatException($"The learner sent weights for behavior handle {weights.Handle}, which it never gave this worker.");
        link.Receive(weights);
    }

    internal void OnStop(in Stop stop)
    {
        StoppedFor = stop.Reason;
        Exit(WorkerExitCode.Stopped, $"the learner stopped the run ({stop.Reason}){(stop.Text.Length > 0 ? ": " + stop.Text : "")}");
    }

    internal void OnModule(in Module module) => _lane.Enqueue(module.Frame.Span);

    bool Connect()
    {
        try
        {
            _channel = _transport.Connect(Args.LearnerEndpoint);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Exit(WorkerExitCode.Error, $"it could not connect to the learner at {Args.LearnerEndpoint}: {e.Message}");
            return false;
        }
        _lane.Connect(_channel);
        _beat = new Heartbeats(Clock, HeartbeatInterval, HeartbeatTimeout);
        _beatAt = Clock.GetTimestamp();
        Send(new Hello(WireProtocol.Version, BuildId, Args.Token, Args.Worker));
        return true;
    }

    void Exit(int code, string reason)
    {
        if (ExitCode is not null) return;
        ExitCode = code;
        ExitReason = reason;
        foreach (var link in _links) link.Close();
        _channel?.Dispose();
        if (code == WorkerExitCode.Stopped) RLLog.Info($"worker {Args.Worker} stops: {reason}.");
        else RLLog.Report(new Diagnostic(Severity.Error, code == WorkerExitCode.Refused ? Learner.WorkerRefused : LearnerLost,
            $"worker {Args.Worker}", $"Worker {Args.Worker} stops: {reason}."));
    }

    WorkerPhase Phase()
    {
        var phase = WorkerPhase.Collecting;
        foreach (var link in _links)
        {
            if (link.IsClosed) continue;
            if (link.Phase == WorkerPhase.Waiting) return WorkerPhase.Waiting;
            if (link.Phase == WorkerPhase.Streaming) phase = WorkerPhase.Streaming;
        }
        return phase;
    }

    int NewestVersion()
    {
        int version = -1;
        foreach (var link in _links) version = Math.Max(version, link.Version);
        return version;
    }

    /// <summary>The steps its sessions took per second since the last heartbeat.</summary>
    float StepsPerSecond()
    {
        long steps = 0;
        foreach (var link in _links) steps += link.Session.Trainer?.TotalSteps ?? 0;
        double seconds = Clock.GetElapsedTime(_beatAt).TotalSeconds;
        float rate = seconds > 0 ? (float)((steps - _stepsAtBeat) / seconds) : 0f;
        _stepsAtBeat = steps;
        _beatAt = Clock.GetTimestamp();
        return rate;
    }
}
