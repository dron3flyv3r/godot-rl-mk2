using System;
using System.Collections.Generic;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Transports;

/// <summary>
/// Learner and workers in one process, over <see cref="LoopbackLink"/>s with real framing, so tests and research scripts
/// run the same bytes as TCP. Endpoints are names within this transport instance (<c>learner</c>); listening on a name
/// already in use, or connecting to one nobody listens on, throws.
/// </summary>
public sealed class LoopbackTransport : ITransport
{
    readonly Dictionary<string, Listener> _listeners = new(StringComparer.Ordinal);

    public int MaxFrameBytes { get; init; } = WireProtocol.MaxFrameBytes;

    public IChannelListener Listen(string endpoint)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);
        lock (_listeners)
        {
            if (_listeners.TryGetValue(endpoint, out var taken) && !taken.Disposed)
                throw new InvalidOperationException($"Something already listens on loopback endpoint '{endpoint}'.");
            var listener = new Listener(this, endpoint);
            _listeners[endpoint] = listener;
            return listener;
        }
    }

    public IMessageChannel Connect(string endpoint)
    {
        Listener? listener;
        lock (_listeners)
            if (!_listeners.TryGetValue(endpoint, out listener) || listener.Disposed)
                throw new InvalidOperationException($"Nothing listens on loopback endpoint '{endpoint}'.");
        var (client, server) = LoopbackLink.Pair();
        listener.Enqueue(new FramedChannel(server, MaxFrameBytes));
        return new FramedChannel(client, MaxFrameBytes);
    }

    sealed class Listener(LoopbackTransport transport, string endpoint) : IChannelListener
    {
        readonly Queue<IMessageChannel> _pending = new();

        public string Endpoint => endpoint;
        public bool Disposed { get; private set; }

        public void Enqueue(IMessageChannel channel)
        {
            lock (_pending) _pending.Enqueue(channel);
        }

        public bool TryAccept(out IMessageChannel? channel)
        {
            lock (_pending)
            {
                bool any = _pending.TryDequeue(out var next);
                channel = next;
                return any;
            }
        }

        public void Dispose()
        {
            Disposed = true;
            lock (transport._listeners)
                if (transport._listeners.TryGetValue(endpoint, out var current) && current == this) transport._listeners.Remove(endpoint);
            lock (_pending)
                while (_pending.TryDequeue(out var left)) left.Dispose();
        }
    }
}
