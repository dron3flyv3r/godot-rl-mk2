using Godot;
using GodotRL.Distributed.Sync;
using GodotRL.Training.MultiProcess.Integration;

namespace GodotRL;

/// <summary>
/// Synchronous rollouts: every worker sends its share of one rollout, the learner updates, then sends the new weights. The
/// default for on-policy algorithms (PPO, A2C); with a fixed seed and layout the run repeats exactly.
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

    protected internal override SyncStrategy CreateStrategy() => BuiltInStrategies.Rollouts(PolicyLag);
}
