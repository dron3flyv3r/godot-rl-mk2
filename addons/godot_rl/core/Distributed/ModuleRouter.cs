using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using GodotRL.Diagnostics;

namespace GodotRL.Distributed;

/// <summary>
/// Module traffic across processes. A <see cref="ProcessRole.Local"/> router has no other process, so what it sends
/// comes back to its own handlers (a module written for workers and a learner runs unchanged in one process); a
/// worker's router has its <c>upstream</c> channel to the learner; a learner's router has one attached channel per
/// worker. Messages are delivered by <see cref="Poll"/>, never inside <see cref="Send"/>. Hosts pass the router in
/// <c>SessionOptions.Messages</c>; modules reach it as <c>TrainingContext.Messages</c>.
/// <para>On the wire a message is u16 channel-name length, the UTF-8 name, then the payload. Between processes the
/// learner and worker carry each frame in a <c>Module</c> message. A frame from another process on a channel nobody
/// here handles is <see cref="Unhandled"/> (once per channel), then dropped: modules may differ by placement.</para>
/// </summary>
public sealed class ModuleRouter
{
    public static readonly DiagnosticCode Unhandled = new("multiprocess.unhandled_module_channel", Severity.Warning,
        "A module message arrived from another process on a channel no module here listens to, so it was dropped.",
        "Usually harmless (the module that listens may run only where training happens, or only where the scene runs); if a module expects it, check that it runs in this process (its Placement).");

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

    /// <summary>
    /// Raised where the scene plays, just before a round's steps go to training: what is sent now is delivered before that
    /// round trains. In one process every tick is a round; with only streamed behaviors, every shipment is.
    /// </summary>
    public event Action? RoundEnding;
    /// <summary>
    /// Raised where training happens once a round is in and its messages are delivered, before anything trains on it. Values
    /// published now take effect with the next round's weights.
    /// </summary>
    public event Action? RoundArrived;
    /// <summary>
    /// Raised on a learner once per tick, with the messages delivered, while no behavior trains in rounds: nothing says which
    /// messages belong together, so all that came count now.
    /// </summary>
    public event Action? StreamArrived;

    internal void EndRound() => RoundEnding?.Invoke();
    internal void ArriveRound() => RoundArrived?.Invoke();
    internal void ArriveStream() => StreamArrived?.Invoke();

    /// <summary>One process: the round that ends here arrives here.</summary>
    internal void PassRound()
    {
        if (RoundEnding is null && RoundArrived is null) return;
        EndRound();
        Poll();
        ArriveRound();
    }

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

    /// <summary>
    /// Delivers received module messages to handlers (the host calls it once per tick). A handler may detach workers (a
    /// stop condition that ends the run does), so each worker is looked up again before every read.
    /// </summary>
    public void Poll()
    {
        while (_local.TryDequeue(out var message)) Deliver(message);
        if (_upstream is not null)
            while (_upstream.TryReceive(out var received)) Receive(received, from: 0);
        for (int i = 0; i < _workerIds.Count; i++)
        {
            int id = _workerIds[i];
            while (_workers.TryGetValue(id, out var channel) && channel.TryReceive(out var received)) Receive(received, from: id);
        }
    }

    public IReadOnlyList<int> Workers => _workerIds;

    void Receive(ReadOnlyMemory<byte> message, int from)
    {
        var span = message.Span;
        if (span.Length < 2) return;
        int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(span);
        if (span.Length < 2 + nameLength) return;
        string name = Encoding.UTF8.GetString(span.Slice(2, nameLength));
        if (!_handlers.TryGetValue(name, out var entry) || entry.Handlers.Count == 0)
        {
            RLLog.WarnOnce(Unhandled, $"A module message on channel '{name}' from {(from == 0 ? "the learner" : $"worker {from}")} has no handler here; it is dropped.", name);
            return;
        }
        Deliver(new ModuleMessage(entry.Channel, from, message[(2 + nameLength)..]));
    }

    void Deliver(in ModuleMessage message)
    {
        if (!_handlers.TryGetValue(message.Channel.Name, out var entry)) return;
        for (int i = 0; i < entry.Handlers.Count; i++) entry.Handlers[i](message);
    }

    static byte[] Frame(ModuleChannel channel, ReadOnlySpan<byte> payload)
    {
        int nameLength = Encoding.UTF8.GetByteCount(channel.Name);
        var frame = new byte[2 + nameLength + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)nameLength);
        Encoding.UTF8.GetBytes(channel.Name, frame.AsSpan(2));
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
