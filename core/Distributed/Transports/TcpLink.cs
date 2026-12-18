using System;
using System.Net.Sockets;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Transports;

/// <summary>A connected TCP socket as a byte link: reads only what has arrived; writes block until the bytes are sent.</summary>
public sealed class TcpLink : IByteLink
{
    readonly Socket _socket;
    bool _closed;
    bool _disposed;

    public TcpLink(Socket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        _socket = socket;
        _socket.NoDelay = true;
    }

    public bool IsOpen => !_closed && _socket.Connected;

    public int Read(Span<byte> into)
    {
        if (_closed) return 0;
        if (_socket.Available == 0)
        {
            if (_socket.Poll(0, SelectMode.SelectRead)) _closed = true;
            return 0;
        }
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
