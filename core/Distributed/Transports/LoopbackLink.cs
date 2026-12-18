using System;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Transports;

/// <summary>
/// One end of an in-memory byte pipe: what one end writes, the other reads. Thread-safe, so a learner and workers may
/// run on different threads of one process. Closing either end closes both.
/// </summary>
public sealed class LoopbackLink : IByteLink
{
    readonly Pipe _inbox;
    readonly Pipe _outbox;

    LoopbackLink(Pipe inbox, Pipe outbox)
    {
        _inbox = inbox;
        _outbox = outbox;
    }

    public static (LoopbackLink A, LoopbackLink B) Pair()
    {
        var aToB = new Pipe();
        var bToA = new Pipe();
        return (new LoopbackLink(bToA, aToB), new LoopbackLink(aToB, bToA));
    }

    public bool IsOpen => !_inbox.Closed && !_outbox.Closed;

    public int Read(Span<byte> into) => _inbox.Read(into);

    public void Write(ReadOnlySpan<byte> bytes)
    {
        if (!_outbox.Closed) _outbox.Write(bytes);
    }

    public void Dispose()
    {
        _inbox.Close();
        _outbox.Close();
    }

    /// <summary>A growing byte queue (one writer, one reader).</summary>
    sealed class Pipe
    {
        readonly object _gate = new();
        byte[] _bytes = new byte[4096];
        int _start;
        int _end;

        public bool Closed { get; private set; }

        public void Write(ReadOnlySpan<byte> bytes)
        {
            lock (_gate)
            {
                if (_end + bytes.Length > _bytes.Length)
                {
                    int used = _end - _start;
                    if (used + bytes.Length > _bytes.Length) Array.Resize(ref _bytes, Math.Max(_bytes.Length * 2, used + bytes.Length));
                    _bytes.AsSpan(_start, used).CopyTo(_bytes);
                    _start = 0;
                    _end = used;
                }
                bytes.CopyTo(_bytes.AsSpan(_end));
                _end += bytes.Length;
            }
        }

        public int Read(Span<byte> into)
        {
            lock (_gate)
            {
                int count = Math.Min(into.Length, _end - _start);
                _bytes.AsSpan(_start, count).CopyTo(into);
                _start += count;
                if (_start == _end) _start = _end = 0;
                return count;
            }
        }

        public void Close()
        {
            lock (_gate) Closed = true;
        }
    }
}
