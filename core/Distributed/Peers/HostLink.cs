using System.Collections.Generic;
using GodotRL.Distributed.Frames;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// One worker's link to one learner behavior host: the first synchronous round it was granted, how many fragments it
/// sent (a fragment's <c>Round</c> counts them, so its learner round is <see cref="FirstRound"/> + that), the fragments
/// waiting for their round and how many agents its last fragment held.
/// </summary>
internal sealed class HostLink
{
    public HostLink(WorkerPeer peer) => Peer = peer;

    public WorkerPeer Peer { get; }
    public int Worker => Peer.Worker;
    /// <summary>-1 while its first grant waits for the next weights (it joined while that round was already being trained).</summary>
    public int FirstRound { get; set; } = -1;
    public int Received { get; set; }
    /// <summary>The newest version sent to it; -1 before its first weights.</summary>
    public int SentVersion { get; set; } = -1;
    public Queue<ReceivedFragment> Waiting { get; } = new();
    /// <summary>Its fragment of the round being gathered; null until it arrived.</summary>
    public ReceivedFragment? InRound { get; set; }
    public int Agents { get; set; }
}
