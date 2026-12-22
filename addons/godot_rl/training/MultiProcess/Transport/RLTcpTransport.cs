using System.Globalization;
using Godot;
using GodotRL.Distributed;
using GodotRL.Distributed.Transports;

namespace GodotRL;

/// <summary>
/// TCP between the processes. It listens inside this machine, on a free port, unless you change it.
/// </summary>
[GlobalClass]
public partial class RLTcpTransport : RLTransport
{
    /// <summary>The address the learner listens on and workers connect to.</summary>
    [Export] public string Host { get; set; } = "127.0.0.1";

    /// <summary>The port to use; 0 (the default) takes a free one.</summary>
    [Export(PropertyHint.Range, "0,65535,1")]
    public int Port { get; set; }

    protected internal override ITransport CreateTransport() => new TcpTransport();

    protected internal override string ListenEndpoint => string.Create(CultureInfo.InvariantCulture, $"{Host}:{Port}");

    /// <summary>The same host on a free port, so a trial never takes the learner's own port.</summary>
    protected internal override string TrialEndpoint => $"{Host}:0";
}
