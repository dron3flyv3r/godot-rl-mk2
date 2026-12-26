using System;
using System.Collections.Generic;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// The learner's end of one worker's channel, from accept to close: it waits for <c>Hello</c>, then (welcomed as a worker
/// id) hands each message to the learner or the behavior host its handle names. A message it cannot read closes the
/// channel with that as the reason (the one decode-failure rule).
/// </summary>
internal sealed class WorkerPeer : WireHandler
{
    readonly Learner _learner;
    readonly Dictionary<ushort, LearnerBehaviorHost> _hosts = new();

    public WorkerPeer(Learner learner, IMessageChannel channel, Heartbeats heartbeats)
    {
        _learner = learner;
        Channel = channel;
        Heartbeats = heartbeats;
    }

    public IMessageChannel Channel { get; }
    public ModuleLane Lane { get; } = new();
    public Heartbeats Heartbeats { get; }
    /// <summary>0 until welcomed.</summary>
    public int Worker { get; private set; }
    public bool IsWelcomed => Worker > 0;
    /// <summary>Why it closed; null while open.</summary>
    public string? ClosedFor { get; private set; }
    public bool IsOpen => ClosedFor is null && Channel.IsOpen;

    public void Welcome(int worker)
    {
        Worker = worker;
        Lane.Connect(Channel);
    }

    public void Link(ushort handle, LearnerBehaviorHost host) => _hosts[handle] = host;

    public void Send<T>(in T message) where T : struct, IWireMessage<T>
    {
        if (IsOpen) Channel.Send(message, _learner.SendBuffer);
    }

    /// <summary>An already encoded message (the weights, encoded once for every worker).</summary>
    public void SendEncoded(ReadOnlySpan<byte> message)
    {
        if (IsOpen) Channel.Send(message);
    }

    /// <summary>Every message that has arrived, in order; stops at the first it cannot read, or once closed.</summary>
    public void Receive()
    {
        while (ClosedFor is null && Channel.TryReceive(out var message))
        {
            Heartbeats.Heard();
            try
            {
                WireDispatch.Dispatch(message, this);
            }
            catch (WireFormatException e)
            {
                Close($"worker {Worker} sent a message the learner cannot read: {e.Message}");
            }
        }
        if (ClosedFor is null && !Channel.IsOpen) ClosedFor = Channel.CloseReason ?? "the channel closed";
    }

    public void Close(string reason)
    {
        ClosedFor ??= reason;
        Lane.Dispose();
        Channel.Dispose();
    }

    public override void On(in Hello message)
    {
        if (IsWelcomed) Unexpected(Hello.Id);
        _learner.Admit(this, message);
    }

    public override void On(in Spec message)
    {
        if (!IsWelcomed) Unexpected(Spec.Id);
        _learner.Request(this, message);
    }

    public override void On(in Fragment message)
    {
        if (!IsWelcomed) Unexpected(Fragment.Id);
        HostOf(message.Handle).Receive(Worker, message);
    }

    public override void On(in StepsRefused message)
    {
        if (!IsWelcomed) Unexpected(StepsRefused.Id);
        HostOf(message.Handle).Refuse(Worker, message);
    }

    public override void On(in Heartbeat message)
    {
        if (IsWelcomed) _learner.HeardFrom(this, message);
    }

    public override void On(in Module message)
    {
        if (!IsWelcomed) Unexpected(Module.Id);
        Lane.Enqueue(message.Frame.Span);
    }

    public override void On(in Refused message) => _learner.RefusedBy(this, message);

    LearnerBehaviorHost HostOf(ushort handle) => _hosts.TryGetValue(handle, out var host)
        ? host
        : throw new WireFormatException($"A message names behavior handle {handle}, which this worker was never given.");
}
