using System;
using System.Buffers.Binary;

namespace GodotRL.Distributed.Wire;

/// <summary>
/// Messages over a byte link: each frame is a u32 little-endian length, then that many bytes. Reads are bounded: a
/// length over <see cref="MaxFrameBytes"/> closes the channel with that as its <see cref="CloseReason"/> (the one
/// decode-failure rule). A received message is a slice of the channel's buffer, valid until the next
/// <see cref="TryReceive"/>. What arrived before the other side closed, or before a send failed, is still received: the
/// channel closes once it is read. The buffers grow to the largest frame and are kept, so receiving allocates nothing after.
/// </summary>
public sealed class FramedChannel : IMessageChannel
{
    const int ReadChunk = 64 << 10;

    readonly IByteLink _link;
    readonly byte[] _length = new byte[WireProtocol.LengthBytes];
    byte[] _buffer = new byte[ReadChunk];
    int _start;
    int _end;
    string? _failure;

    public FramedChannel(IByteLink link, int maxFrameBytes = WireProtocol.MaxFrameBytes)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFrameBytes, 1);
        _link = link;
        MaxFrameBytes = maxFrameBytes;
    }

    public int MaxFrameBytes { get; }
    public bool IsOpen => CloseReason is null && _failure is null;
    public string? CloseReason { get; private set; }

    public void Send(ReadOnlySpan<byte> message)
    {
        if (!IsOpen || !_link.IsOpen) return;
        if (message.Length > MaxFrameBytes)
        {
            Close($"a message of {message.Length} bytes is over the {MaxFrameBytes}-byte frame limit");
            return;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(_length, (uint)message.Length);
        try
        {
            _link.Write(_length);
            _link.Write(message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _failure = $"sending failed: {e.Message}";
        }
    }

    public bool TryReceive(out ReadOnlyMemory<byte> message)
    {
        message = default;
        if (CloseReason is not null) return false;
        if (TryTakeFrame(out message) || TryReadFrame(out message)) return true;
        if (CloseReason is not null || !HasEnded) return false;
        if (TryReadFrame(out message)) return true;
        Close(_failure ?? (_end > _start ? "the other side closed the channel in the middle of a message" : "the other side closed the channel"));
        return false;
    }

    /// <summary>Nothing arrives from now on; the last message may have arrived since the link was read, so read it once more.</summary>
    bool HasEnded => _failure is not null || !_link.IsOpen;

    bool TryReadFrame(out ReadOnlyMemory<byte> message)
    {
        Fill();
        return TryTakeFrame(out message);
    }

    /// <summary>Closes the link; the reason stays readable (null reason: closed on purpose).</summary>
    public void Close(string reason)
    {
        CloseReason ??= reason;
        _link.Dispose();
    }

    public void Dispose() => Close("closed");

    bool TryTakeFrame(out ReadOnlyMemory<byte> message)
    {
        message = default;
        int available = _end - _start;
        if (available < WireProtocol.LengthBytes) return false;
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.AsSpan(_start));
        if (length > MaxFrameBytes)
        {
            Close($"a frame of {length} bytes is over the {MaxFrameBytes}-byte limit");
            return false;
        }
        int frame = WireProtocol.LengthBytes + (int)length;
        if (available < frame)
        {
            Reserve(frame);
            return false;
        }
        message = _buffer.AsMemory(_start + WireProtocol.LengthBytes, (int)length);
        _start += frame;
        return true;
    }

    void Fill()
    {
        if (_start == _end) _start = _end = 0;
        while (true)
        {
            if (_end == _buffer.Length) Compact();
            if (_end == _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
            int read;
            try
            {
                read = _link.Read(_buffer.AsSpan(_end));
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                _failure ??= $"receiving failed: {e.Message}";
                return;
            }
            if (read <= 0) break;
            _end += read;
        }
    }

    /// <summary>Room for a whole frame of <paramref name="frame"/> bytes from <see cref="_start"/>.</summary>
    void Reserve(int frame)
    {
        if (_start + frame <= _buffer.Length) return;
        Compact();
        if (frame > _buffer.Length) Array.Resize(ref _buffer, Math.Max(frame, _buffer.Length * 2));
    }

    void Compact()
    {
        if (_start == 0) return;
        _buffer.AsSpan(_start, _end - _start).CopyTo(_buffer);
        _end -= _start;
        _start = 0;
    }
}
