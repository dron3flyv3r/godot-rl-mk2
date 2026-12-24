using Godot;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// Rounds: each worker sends its share, the learner trains once all shares are in, then sends the new policy. What PPO and
/// A2C use when <c>Sync</c> is empty. The order in which steps arrive does not matter.
/// <para>Set on the node it serves every behavior, off-policy ones (SAC) too: the learner waits for each round's steps,
/// then updates as the algorithm's store says (a replay store warms up first).</para>
/// </summary>
[GlobalClass]
public partial class RLSyncRollouts : RLSyncStrategy
{
    /// <summary>
    /// 0 (the default): workers wait for the new policy, as in one process. 1: they collect the next round while the learner updates, with
    /// a policy one update old. In both, the order in which steps arrive does not matter.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,1")]
    public int PolicyLag { get; set; }

    protected internal override SyncStrategy CreateStrategy() => new SynchronousRollouts(PolicyLag);
}
