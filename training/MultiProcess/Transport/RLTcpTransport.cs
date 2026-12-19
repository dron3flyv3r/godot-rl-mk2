using System.Globalization;
using Godot;
using GodotRL.Distributed;
using GodotRL.Distributed.Transports;

namespace GodotRL;

/// <summary>TCP between processes. The default listens on this machine's loopback address, on a free port.</summary>
[GlobalClass]
public partial class RLTcpTransport : RLTransport
{
    /// <summary>The address the learner listens on; workers connect to it.</summary>
    [Export] public string Host { get; set; } = "127.0.0.1";

    /// <summary>The port the learner listens on; 0 takes a free one.</summary>
    [Export(PropertyHint.Range, "0,65535,1")]
    public int Port { get; set; }

    protected internal override ITransport CreateTransport() => new TcpTransport();

    protected internal override string ListenEndpoint => string.Create(CultureInfo.InvariantCulture, $"{Host}:{Port}");

    /// <summary>The same host on a free port, so a trial never takes the learner's own port.</summary>
    protected internal override string TrialEndpoint => $"{Host}:0";
}
