using GodotRL.Data;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Seam: when the learner takes a worker's steps and when it updates. Built-ins: <see cref="SynchronousRollouts"/>
/// (on-policy; the default for <see cref="LearningMode.OnPolicy"/>) and <see cref="StreamedSteps"/> (off-policy). A
/// researcher's own strategy (IMPALA-style lag correction) is a subclass, plus an <c>RLSyncStrategy</c> resource leaf when
/// it needs Inspector settings. The learner and every worker build the same strategy for a behavior: workers read
/// <see cref="Kind"/> (wait at a round's end, or stream) and <see cref="PlanFragments"/> (how many steps to send).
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

    /// <summary>The built-in for a store that learns this way: synchronous rollouts (lag 0) on-policy, streamed steps off-policy.</summary>
    public static SyncStrategy For(LearningMode mode) =>
        mode == LearningMode.OffPolicy ? new StreamedSteps() : new SynchronousRollouts();
}
