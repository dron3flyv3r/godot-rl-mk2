using System;

namespace GodotRL.Distributed.Wire;

/// <summary>
/// Seam: a connected two-way byte stream that never blocks on read (a socket, an in-memory pipe). <see cref="FramedChannel"/>
/// turns one into messages.
/// </summary>
public interface IByteLink : IDisposable
{
    /// <summary>False once either side closed it or it failed.</summary>
    bool IsOpen { get; }
    /// <summary>Copies the bytes that have arrived into <paramref name="into"/>; 0 when none have (never waits).</summary>
    int Read(Span<byte> into);
    void Write(ReadOnlySpan<byte> bytes);
}
