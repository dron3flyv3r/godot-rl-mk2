using System;
using GodotRL.State;

namespace GodotRL.Distributed;

/// <summary>A process's role. Mirrored in GDScript (same values). The core runs <see cref="Local"/> only.</summary>
public enum ProcessRole : byte { None = 0, Local = 1, Learner = 2, Worker = 3, Calibrate = 4 }

/// <summary>Seam: a byte channel between processes (TCP, pipes, in-memory for tests). Not in the core.</summary>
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

/// <summary>Seam: opens channels (learner listens, worker connects).</summary>
public interface ITransport
{
    IChannelListener Listen(string address);
    IMessageChannel Connect(string address);
}

/// <summary>A module's named channel across processes.</summary>
public sealed class ModuleChannel
{
    internal ModuleChannel(string name) => Name = name;
    public string Name { get; }
    public void Send(ReadOnlySpan<byte> message) => throw new NotImplementedException();
    public event Action<ReadOnlyMemory<byte>>? Received;
    internal void Deliver(ReadOnlyMemory<byte> message) => Received?.Invoke(message);
}

/// <summary>Module traffic across processes. In a single process every channel is local and loops back to nobody.</summary>
public sealed class ModuleRouter
{
    public ModuleChannel Channel(string name) => throw new NotImplementedException();
    public ProcessRole Role => ProcessRole.Local;
    internal PolicySnapshot? Latest => null;
}
