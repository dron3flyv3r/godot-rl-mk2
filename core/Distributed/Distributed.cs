using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Distributed;

/// <summary>A process's role. Mirrored as <c>RL.ProcessRole</c> (same values). The core runs <see cref="Local"/> only.</summary>
public enum ProcessRole : byte { None = 0, Local = 1, Learner = 2, Worker = 3, Calibrate = 4 }

/// <summary>Seam: a connected byte channel between processes (TCP, pipes, loopback for tests).</summary>
public interface IMessageChannel : IDisposable
{
    void Send(ReadOnlySpan<byte> message);
    bool TryReceive(out ReadOnlyMemory<byte> message);
}

/// <summary>Seam: accepts worker channels on the learner.</summary>
public interface IChannelListener : IDisposable
{
    bool TryAccept(out IMessageChannel? channel);
}

/// <summary>Seam: opens channels (learner listens, worker connects). The endpoint is opaque to the core.</summary>
public interface ITransport
{
    IChannelListener Listen(string endpoint);
    IMessageChannel Connect(string endpoint);
}

/// <summary>
/// Typed name of one module channel (<c>lab.selfplay/opponents</c>; extension ids carry a dotted owner).
/// Declared once as <c>static readonly</c> beside the module that owns the traffic.
/// </summary>
public sealed class ModuleChannel : Key
{
    public ModuleChannel(string name, string? label = null) : base(name, label) { }
}

/// <summary>One message on a module channel: who sent it (0 = learner or local, n = worker n) and the payload.</summary>
public readonly record struct ModuleMessage(ModuleChannel Channel, int From, ReadOnlyMemory<byte> Payload);

/// <summary>
/// Module traffic across processes. A <see cref="ProcessRole.Local"/> router delivers nothing anywhere (there is
/// no other process); a worker's router has its <c>upstream</c> channel to the learner; a learner's router has
/// one attached channel per worker. Hosts pass the router in <c>SessionOptions.Messages</c>; modules reach it as
/// <c>TrainingContext.Messages</c>.
/// </summary>
public sealed class ModuleRouter
{
    public ModuleRouter(ProcessRole role, IMessageChannel? upstream = null) => throw new NotImplementedException();

    public ProcessRole Role => throw new NotImplementedException();
    /// <summary>Learner: a worker's channel; messages from it carry <c>From = worker</c>.</summary>
    public void Attach(int worker, IMessageChannel channel) => throw new NotImplementedException();
    public void Detach(int worker) => throw new NotImplementedException();

    /// <summary>Handles messages on <paramref name="channel"/>; dispose the result to stop.</summary>
    public IDisposable On(ModuleChannel channel, Action<ModuleMessage> handler) => throw new NotImplementedException();
    /// <summary>Worker: to the learner. Learner: to worker <paramref name="to"/>. Local: dropped.</summary>
    public void Send(ModuleChannel channel, ReadOnlySpan<byte> payload, int to = 0) => throw new NotImplementedException();
    /// <summary>Learner: to every worker. Elsewhere: dropped.</summary>
    public void Broadcast(ModuleChannel channel, ReadOnlySpan<byte> payload) => throw new NotImplementedException();
    /// <summary>Delivers received module messages to handlers (the host calls it once per tick).</summary>
    public void Poll() => throw new NotImplementedException();
    public IReadOnlyList<int> Workers => throw new NotImplementedException();

    internal PolicySnapshot? Latest => null;
}
