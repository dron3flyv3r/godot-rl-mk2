using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Seam: when the learner takes a worker's steps and when it updates. Built-ins: synchronous rollouts (on-policy; the
/// default for <c>LearningMode.OnPolicy</c>) and streamed steps (off-policy). A researcher's own strategy (IMPALA-style
/// lag correction) is a subclass, plus an <c>RLSyncStrategy</c> resource leaf when it needs Inspector settings.
/// </summary>
public abstract class SyncStrategy
{
    public abstract SyncKind Kind { get; }
    /// <summary>The oldest policy a fragment may come from, in versions behind the learner (the status shows it).</summary>
    public abstract int MaxPolicyLag { get; }
    /// <summary>Whether a fragment taken with <paramref name="fragmentVersion"/> is trained on (else it is dropped and counted).</summary>
    public abstract bool AcceptFragment(int fragmentVersion, int learnerVersion);
    /// <summary>Whether the learner updates now, given what <paramref name="round"/> holds.</summary>
    public abstract bool ReadyToUpdate(SyncRound round);
    /// <summary>How many steps each agent takes per round, for <paramref name="layout"/> and the trainer's update size.</summary>
    public abstract FragmentPlan PlanFragments(WorkerLayout layout, int agentsPerCopy, int stepsPerUpdate, int minStepsPerAgent);
}
