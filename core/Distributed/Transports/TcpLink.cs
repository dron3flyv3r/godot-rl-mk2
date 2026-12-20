using System;
using System.Net.Sockets;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Transports;

/// <summary>
/// A connected TCP socket as a byte link: reads only what has arrived; writes block until the bytes are sent, or throw
/// once the other side has read nothing for the send timeout (the channel then closes).
/// </summary>
public sealed class TcpLink : IByteLink
{
    readonly Socket _socket;
    bool _closed;
    bool _disposed;

    public TcpLink(Socket socket, TimeSpan sendTimeout)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(sendTimeout, TimeSpan.Zero);
        _socket = socket;
        _socket.NoDelay = true;
        _socket.SendTimeout = (int)Math.Min(int.MaxValue, sendTimeout.TotalMilliseconds);
    }

    public bool IsOpen => !_closed && _socket.Connected;

    /// <summary>
    /// Takes what has arrived; 0 when nothing has. A readable socket is read even when nothing seemed to be there a moment
    /// before (bytes can arrive between the two checks), so only a receive of 0 bytes, the end of the stream, closes the link.
    /// </summary>
    public int Read(Span<byte> into)
    {
        if (_closed) return 0;
        if (_socket.Available == 0 && !_socket.Poll(0, SelectMode.SelectRead)) return 0;
        int read = _socket.Receive(into, SocketFlags.None);
        if (read == 0) _closed = true;
        return read;
    }

    public void Write(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty && !_closed)
        {
            int sent = _socket.Send(bytes, SocketFlags.None);
            bytes = bytes[sent..];
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _closed = true;
        try
        {
            _socket.Shutdown(SocketShutdown.Both);
        }
        catch (SocketException) { }
        _socket.Dispose();
    }
}
