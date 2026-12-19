using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// A worker process's end of its channel to a host (the learner, or a calibration trial's host), from connect to exit:
/// it connects at its first <see cref="Receive"/>, says <c>Hello</c>, takes <c>Welcome</c> (once), and ends with the
/// process's exit code (<see cref="WorkerExitCode"/>): <c>Stop</c> is 0; <c>Refused</c> is 3; a channel that closes, a
/// host silent for the heartbeat timeout (before or after the welcome), a failed connect or a message it cannot read is 1.
/// Every other message goes to the <c>On</c> overrides of a subclass; <see cref="Welcomed"/> and <see cref="Exited"/> are
/// its hooks. The owner sends heartbeats when <see cref="BeatDue"/> says so, with what it knows.
/// </summary>
internal class ClientLink : WireHandler, IDisposable
{
    readonly ITransport _transport;
    readonly string _buildId;
    readonly TimeProvider _clock;
    readonly TimeSpan _heartbeatInterval;
    readonly TimeSpan _heartbeatTimeout;
    readonly WireBuffer _send = new();
    IMessageChannel? _channel;
    Heartbeats? _beat;

    public ClientLink(ITransport transport, WorkerArgs args, string buildId, TimeSpan heartbeatInterval, TimeSpan heartbeatTimeout,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(buildId);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(heartbeatInterval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(heartbeatTimeout, heartbeatInterval);
        _transport = transport;
        Args = args;
        _buildId = buildId;
        _heartbeatInterval = heartbeatInterval;
        _heartbeatTimeout = heartbeatTimeout;
        _clock = clock;
    }

    public WorkerArgs Args { get; }
    /// <summary>The channel to the host once connected; null before.</summary>
    public IMessageChannel? Channel => _channel;
    public bool IsWelcomed { get; private set; }
    /// <summary>Set when the link is over: the code the process exits with (<see cref="WorkerExitCode"/>).</summary>
    public int? ExitCode { get; private set; }
    /// <summary>Why it is over, in words; null while it is up.</summary>
    public string? ExitReason { get; private set; }
    /// <summary>Why the host stopped it, when it did.</summary>
    public StopReason? StoppedFor { get; private set; }

    /// <summary>Connects (the first time) and reads every message that arrived; ends the link when the host is gone or silent.</summary>
    public void Receive()
    {
        if (ExitCode is not null) return;
        if (_channel is null && !Connect()) return;
        var channel = _channel!;
        while (ExitCode is null && channel.TryReceive(out var message))
        {
            _beat!.Heard();
            try
            {
                WireDispatch.Dispatch(message, this);
            }
            catch (WireFormatException e)
            {
                Exit(WorkerExitCode.Error, $"the learner sent a message this worker cannot read: {e.Message}");
            }
        }
        if (ExitCode is not null) return;
        if (!channel.IsOpen) Exit(WorkerExitCode.Error, "the learner closed the channel: " + (channel.CloseReason ?? "closed"));
        else if (_beat!.IsSilent) Exit(WorkerExitCode.Error, $"no word from the learner for {_beat.Silence.TotalSeconds:0} s");
    }

    /// <summary>True (and the interval restarts) when the link is welcomed, up, and its next heartbeat is due.</summary>
    public bool BeatDue() => IsWelcomed && ExitCode is null && _beat!.Due();

    public void Send<T>(in T message) where T : struct, IWireMessage<T>
    {
        if (_channel is { IsOpen: true } channel && ExitCode is null) channel.Send(message, _send);
    }

    /// <summary>Ends the link with <paramref name="code"/> (the first call wins): the channel closes and the outcome is logged.</summary>
    public void Exit(int code, string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        if (ExitCode is not null) return;
        ExitCode = code;
        ExitReason = reason;
        _channel?.Dispose();
        Exited(code, reason);
        if (code == WorkerExitCode.Stopped) RLLog.Info($"worker {Args.Worker} stops: {reason}.");
        else RLLog.Report(new Diagnostic(Severity.Error, code == WorkerExitCode.Refused ? Learner.WorkerRefused : WorkerClient.LearnerLost,
            $"worker {Args.Worker}", $"Worker {Args.Worker} stops: {reason}."));
    }

    public void Dispose() => _channel?.Dispose();

    public sealed override void On(in Welcome message)
    {
        if (IsWelcomed) throw new WireFormatException("The learner welcomed this worker twice.");
        IsWelcomed = true;
        Welcomed(message);
    }

    public sealed override void On(in Refused message) =>
        Exit(WorkerExitCode.Refused, $"the learner refused this worker ({message.Reason}): {message.Text}");

    public sealed override void On(in Stop message)
    {
        StoppedFor = message.Reason;
        Exit(WorkerExitCode.Stopped, $"the learner stopped the run ({message.Reason}){(message.Text.Length > 0 ? ": " + message.Text : "")}");
    }

    public sealed override void On(in Heartbeat message) { }

    /// <summary>The host welcomed this worker; <paramref name="message"/> is valid during the call only.</summary>
    protected virtual void Welcomed(in Welcome message) { }

    /// <summary>The link ended with <paramref name="code"/>; the channel is already closed.</summary>
    protected virtual void Exited(int code, string reason) { }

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
        _beat = new Heartbeats(_clock, _heartbeatInterval, _heartbeatTimeout);
        Send(new Hello(WireProtocol.Version, _buildId, Args.Token, Args.Worker));
        return true;
    }
}
