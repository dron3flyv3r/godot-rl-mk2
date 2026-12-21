using System;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Off-policy streaming: workers never wait; each sends a fragment every <see cref="FragmentSteps"/> steps (Auto: their
/// share of an update, at least <see cref="AutoMinimumSteps"/>) and loads newer weights as they arrive. The learner adds
/// fragments to its replay store as they come and updates whenever its store is ready; a fragment more than
/// <see cref="MaxPolicyLag"/> versions old is dropped. Not reproducible: arrival order decides.
/// </summary>
public sealed class StreamedSteps : SyncStrategy
{
    /// <summary>The smallest Auto fragment: fewer steps per message would spend more time on the wire than in it.</summary>
    public const int AutoMinimumSteps = 32;
    public const int DefaultMaxPolicyLag = 8;

    readonly int _maxPolicyLag;

    public StreamedSteps(int maxPolicyLag = DefaultMaxPolicyLag, int fragmentSteps = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxPolicyLag);
        ArgumentOutOfRangeException.ThrowIfNegative(fragmentSteps);
        _maxPolicyLag = maxPolicyLag;
        FragmentSteps = fragmentSteps;
    }

    /// <summary>Steps per fragment from one worker; 0 = Auto.</summary>
    public int FragmentSteps { get; }
    public override SyncKind Kind => SyncKind.Streamed;
    public override int MaxPolicyLag => _maxPolicyLag;
    public override SyncTerms Terms => new(Kind, _maxPolicyLag, FragmentSteps);

    public override bool AcceptFragment(int fragmentVersion, int learnerVersion) => learnerVersion - fragmentVersion <= _maxPolicyLag;

    /// <summary>Whenever the trainer's own store is ready (a replay store's warm-up and cadence).</summary>
    public override bool ReadyToUpdate(SyncRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.TrainerReady;
    }

    public override FragmentPlan PlanFragments(WorkerLayout layout, int agentsPerCopy, int stepsPerUpdate, int minStepsPerAgent)
    {
        int perCopy = Math.Max(1, agentsPerCopy);
        int workerAgents = layout.CopiesPerWorker * perCopy;
        int steps = FragmentSteps > 0
            ? FragmentSteps
            : Math.Max(AutoMinimumSteps, (Math.Max(1, stepsPerUpdate) + layout.Workers - 1) / layout.Workers);
        return new FragmentPlan((steps + workerAgents - 1) / workerAgents, layout.Agents(perCopy));
    }
}
