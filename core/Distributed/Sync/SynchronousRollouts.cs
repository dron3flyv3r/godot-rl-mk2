using System;
using GodotRL.Data;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Synchronous rounds, for any store: every live worker collects its share of one update, sends it, and the learner
/// trains once all shares of the round are in, merged in worker-id order (so a fixed layout and seed rerun bit for bit);
/// an off-policy store updates when the round made it ready. With
/// <see cref="PolicyLag"/> 0 a round is taken with the newest weights and workers wait for the next ones; with 1 workers
/// collect the next round while the learner updates (pipelined), always exactly one version behind, still reproducible.
/// <para>Shares: each agent gives <c>ceil(update size / agents)</c> steps, where the update size is the larger of
/// Steps per update and agents × the step floor (<see cref="StepFloor.UpdateSize"/>). A worker's fragment is its agents
/// × that, so the update size holds however the agents are spread.</para>
/// </summary>
public sealed class SynchronousRollouts : SyncStrategy
{
    public SynchronousRollouts(int policyLag = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(policyLag);
        PolicyLag = policyLag;
    }

    /// <summary>Rounds a worker collects ahead of the learner's newest version: 0 (strict) or more (pipelined).</summary>
    public int PolicyLag { get; }
    public override SyncKind Kind => SyncKind.Rollouts;
    public override int MaxPolicyLag => PolicyLag;

    public override bool AcceptFragment(int fragmentVersion, int learnerVersion) => learnerVersion - fragmentVersion <= PolicyLag;

    /// <summary>Every live worker the round waits for has sent its share (and at least one is live).</summary>
    public override bool ReadyToUpdate(SyncRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.Expected.Count > 0 && round.FragmentsIn == round.Expected.Count;
    }

    public override FragmentPlan PlanFragments(WorkerLayout layout, int agentsPerCopy, int stepsPerUpdate, int minStepsPerAgent)
    {
        int agents = layout.Agents(Math.Max(1, agentsPerCopy));
        int size = StepFloor.UpdateSize(Math.Max(1, stepsPerUpdate), agents, minStepsPerAgent);
        return new FragmentPlan((size + agents - 1) / agents, agents);
    }
}
