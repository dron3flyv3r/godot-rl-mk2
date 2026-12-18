using System;
using System.Collections.Generic;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Distributed;

/// <summary>A process's role. Mirrored as <c>RL.ProcessRole</c> (same values). The core runs <see cref="Local"/> only.</summary>
[GdMirror("res://addons/godot_rl/runtime/rl.gd")]
public enum ProcessRole : byte { None = 0, Local = 1, Learner = 2, Worker = 3, Calibrate = 4 }

/// <summary>
/// Seam: a connected message channel between processes (TCP, pipes, loopback for tests). A received message may be a
/// slice of the channel's buffer, valid until the next <see cref="TryReceive"/>.
/// </summary>
public interface IMessageChannel : IDisposable
{
    void Send(ReadOnlySpan<byte> message);
    bool TryReceive(out ReadOnlyMemory<byte> message);
    /// <summary>False once either side closed the channel or a frame could not be read.</summary>
    bool IsOpen => true;
    /// <summary>Why the channel closed (a malformed frame, the other side left); null while open.</summary>
    string? CloseReason => null;
}

/// <summary>Seam: accepts worker channels on the learner; never blocks.</summary>
public interface IChannelListener : IDisposable
{
    /// <summary>Where workers connect: the endpoint asked for, with a free port filled in (<c>127.0.0.1:0</c> → <c>127.0.0.1:41873</c>).</summary>
    string Endpoint { get; }
    bool TryAccept(out IMessageChannel? channel);
}

/// <summary>Seam: opens channels (learner listens, worker connects). The endpoint's form belongs to the transport.</summary>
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
/// Module traffic across processes. A <see cref="ProcessRole.Local"/> router has no other process, so what it sends
/// comes back to its own handlers (a module written for workers and a learner runs unchanged in one process); a
/// worker's router has its <c>upstream</c> channel to the learner; a learner's router has one attached channel per
/// worker. Messages are delivered by <see cref="Poll"/>, never inside <see cref="Send"/>. Hosts pass the router in
/// <c>SessionOptions.Messages</c>; modules reach it as <c>TrainingContext.Messages</c>.
/// <para>On the wire a message is u16 channel-name length, the UTF-8 name, then the payload.</para>
/// </summary>
public sealed class ModuleRouter
{
    readonly IMessageChannel? _upstream;
    readonly SortedDictionary<int, IMessageChannel> _workers = new();
    readonly Dictionary<string, (ModuleChannel Channel, List<Action<ModuleMessage>> Handlers)> _handlers = new(StringComparer.Ordinal);
    readonly Queue<ModuleMessage> _local = new();
    readonly List<int> _workerIds = new();

    public ModuleRouter(ProcessRole role, IMessageChannel? upstream = null)
    {
        if (role == ProcessRole.Worker && upstream is null) throw new ArgumentNullException(nameof(upstream), "A worker's router needs its channel to the learner.");
        Role = role;
        _upstream = upstream;
    }

    public ProcessRole Role { get; }

    /// <summary>Learner: a worker's channel; messages from it carry <c>From = worker</c>.</summary>
    public void Attach(int worker, IMessageChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        if (Role != ProcessRole.Learner) throw new InvalidOperationException($"Only a learner's router attaches workers; this one is {Role}.");
        ArgumentOutOfRangeException.ThrowIfLessThan(worker, 1);
        _workers[worker] = channel;
        RefreshWorkers();
    }

    public void Detach(int worker)
    {
        if (_workers.Remove(worker)) RefreshWorkers();
    }

    /// <summary>Handles messages on <paramref name="channel"/>; dispose the result to stop.</summary>
    public IDisposable On(ModuleChannel channel, Action<ModuleMessage> handler)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(handler);
        if (!_handlers.TryGetValue(channel.Name, out var entry))
        {
            entry = (channel, new List<Action<ModuleMessage>>());
            _handlers[channel.Name] = entry;
        }
        entry.Handlers.Add(handler);
        return new Subscription(entry.Handlers, handler);
    }

    /// <summary>Worker: to the learner. Learner: to worker <paramref name="to"/>. Local: back to this router's handlers.</summary>
    public void Send(ModuleChannel channel, ReadOnlySpan<byte> payload, int to = 0)
    {
        ArgumentNullException.ThrowIfNull(channel);
        switch (Role)
        {
            case ProcessRole.Worker:
                _upstream!.Send(Frame(channel, payload));
                break;
            case ProcessRole.Learner:
                if (_workers.TryGetValue(to, out var worker)) worker.Send(Frame(channel, payload));
                break;
            default:
                _local.Enqueue(new ModuleMessage(channel, 0, payload.ToArray()));
                break;
        }
    }

    /// <summary>Learner: to every worker. Local: back to this router's handlers. Worker: dropped.</summary>
    public void Broadcast(ModuleChannel channel, ReadOnlySpan<byte> payload)
    {
        ArgumentNullException.ThrowIfNull(channel);
        if (Role == ProcessRole.Learner)
        {
            var frame = Frame(channel, payload);
            foreach (var worker in _workers.Values) worker.Send(frame);
        }
        else if (Role != ProcessRole.Worker) _local.Enqueue(new ModuleMessage(channel, 0, payload.ToArray()));
    }

    /// <summary>Delivers received module messages to handlers (the host calls it once per tick).</summary>
    public void Poll()
    {
        while (_local.TryDequeue(out var message)) Deliver(message);
        if (_upstream is not null)
            while (_upstream.TryReceive(out var received)) Receive(received, from: 0);
        foreach (int id in _workerIds)
            while (_workers[id].TryReceive(out var received)) Receive(received, from: id);
    }

    public IReadOnlyList<int> Workers => _workerIds;

    internal PolicySnapshot? Latest => null;

    void Receive(ReadOnlyMemory<byte> message, int from)
    {
        var span = message.Span;
        if (span.Length < 2) return;
        int nameLength = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(span);
        if (span.Length < 2 + nameLength) return;
        string name = System.Text.Encoding.UTF8.GetString(span.Slice(2, nameLength));
        if (!_handlers.TryGetValue(name, out var entry)) return;
        Deliver(new ModuleMessage(entry.Channel, from, message[(2 + nameLength)..]));
    }

    void Deliver(in ModuleMessage message)
    {
        if (!_handlers.TryGetValue(message.Channel.Name, out var entry)) return;
        for (int i = 0; i < entry.Handlers.Count; i++) entry.Handlers[i](message);
    }

    static byte[] Frame(ModuleChannel channel, ReadOnlySpan<byte> payload)
    {
        int nameLength = System.Text.Encoding.UTF8.GetByteCount(channel.Name);
        var frame = new byte[2 + nameLength + payload.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)nameLength);
        System.Text.Encoding.UTF8.GetBytes(channel.Name, frame.AsSpan(2));
        payload.CopyTo(frame.AsSpan(2 + nameLength));
        return frame;
    }

    void RefreshWorkers()
    {
        _workerIds.Clear();
        _workerIds.AddRange(_workers.Keys);
    }

    sealed class Subscription(List<Action<ModuleMessage>> handlers, Action<ModuleMessage> handler) : IDisposable
    {
        public void Dispose() => handlers.Remove(handler);
    }
}
