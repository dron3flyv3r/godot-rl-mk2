using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Transports;

/// <summary>
/// Channels over TCP. Endpoints are <c>host:port</c> (an IPv4 or IPv6 address, or a host name); listening on port 0 takes a
/// free port, which the listener's <see cref="IChannelListener.Endpoint"/> names. Accepting never blocks; connecting
/// waits at most <see cref="ConnectTimeout"/>; a send that the other side does not read for <see cref="SendTimeout"/>
/// closes the channel, so a frozen peer is lost (and restarted) instead of freezing this process.
/// </summary>
public sealed class TcpTransport : ITransport
{
    public int MaxFrameBytes { get; init; } = WireProtocol.MaxFrameBytes;
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>As long as the learner and workers wait for a silent peer's heartbeat by default.</summary>
    public TimeSpan SendTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public IChannelListener Listen(string endpoint)
    {
        var at = Parse(endpoint);
        var socket = new Socket(at.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
        try
        {
            socket.Bind(at);
            socket.Listen(64);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        return new Listener(socket, MaxFrameBytes, SendTimeout);
    }

    public IMessageChannel Connect(string endpoint)
    {
        var at = Parse(endpoint);
        var socket = new Socket(at.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            var connecting = socket.ConnectAsync(at);
            if (!connecting.Wait(ConnectTimeout)) throw new TimeoutException($"Connecting to {endpoint} took over {ConnectTimeout.TotalSeconds:0} s.");
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        return new FramedChannel(new TcpLink(socket, SendTimeout), MaxFrameBytes);
    }

    /// <summary><c>host:port</c>; the port is after the last colon (IPv6 addresses may be in brackets).</summary>
    public static IPEndPoint Parse(string endpoint)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);
        int colon = endpoint.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(endpoint.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port > IPEndPoint.MaxPort)
            throw new FormatException($"'{endpoint}' is not host:port.");
        string host = endpoint[..colon].Trim('[', ']');
        if (IPAddress.TryParse(host, out var address)) return new IPEndPoint(address, port);
        foreach (var candidate in Dns.GetHostAddresses(host))
            if (candidate.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6) return new IPEndPoint(candidate, port);
        throw new FormatException($"Host '{host}' has no address.");
    }

    public static string Format(IPEndPoint endpoint) =>
        endpoint.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{endpoint.Address}]:{endpoint.Port.ToString(CultureInfo.InvariantCulture)}"
            : $"{endpoint.Address}:{endpoint.Port.ToString(CultureInfo.InvariantCulture)}";

    sealed class Listener(Socket socket, int maxFrameBytes, TimeSpan sendTimeout) : IChannelListener
    {
        public string Endpoint { get; } = Format((IPEndPoint)socket.LocalEndPoint!);

        public bool TryAccept(out IMessageChannel? channel)
        {
            channel = null;
            if (!socket.Poll(0, SelectMode.SelectRead)) return false;
            Socket accepted;
            try
            {
                accepted = socket.Accept();
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock)
            {
                return false;
            }
            accepted.Blocking = true;
            channel = new FramedChannel(new TcpLink(accepted, sendTimeout), maxFrameBytes);
            return true;
        }

        public void Dispose() => socket.Dispose();
    }
}
