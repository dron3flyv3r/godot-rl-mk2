using Godot;
using GodotRL.Distributed.Sync;

namespace GodotRL;

/// <summary>
/// Synchronous rollouts: every worker sends its share of one round, the learner trains on the round, then sends the
/// weights of the next. The default for on-policy algorithms (PPO, A2C); set here it serves every behavior, off-policy
/// ones (SAC) too: the learner waits for each round's steps, then updates as the algorithm's store says (a replay store
/// warms up first), so with a fixed seed and layout the run repeats exactly.
/// </summary>
[GlobalClass]
public partial class RLSyncRollouts : RLSyncStrategy
{
    /// <summary>
    /// 0: strict, every rollout is taken with the newest weights (matches one process). 1: pipelined, workers collect the
    /// next rollout while the learner updates, so it is always exactly one version old (still repeatable).
    /// </summary>
    [Export(PropertyHint.Range, "0,1,1")]
    public int PolicyLag { get; set; }

    protected internal override SyncStrategy CreateStrategy() => new SynchronousRollouts(PolicyLag);
}
