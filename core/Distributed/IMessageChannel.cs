using System;

namespace GodotRL.Distributed;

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
