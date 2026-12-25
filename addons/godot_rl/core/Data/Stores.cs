using System;
using System.Collections.Generic;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Data;

/// <summary>On-policy (collect, update, discard) or off-policy (replay). Said once, by the store.</summary>
public enum LearningMode : byte { OnPolicy, OffPolicy }

/// <summary>What a store is built from: the step spec (open until the trainer freezes it), agents, its own rng stream.</summary>
public sealed record StoreSpec(StepSpec Steps, int Agents, Rng Rng)
{
    /// <summary>The fewest steps each active agent gives one on-policy update (<see cref="StepFloor"/>, resolved); 0 for none.</summary>
    public int MinStepsPerAgent { get; init; }
}

/// <summary>
/// What <see cref="ExperienceStore.Ready"/> reads: steps added since the last update, rows held, updates done, and the
/// active agents (<see cref="ActiveAgents"/>) an on-policy update is scaled by.
/// </summary>
public readonly record struct StorageStatus(int NewSteps, long Stored, int Updates)
{
    public int Agents { get; init; }
}

/// <summary>
/// A store of experience an algorithm samples from. Subclass it outside the plugin for prioritized replay,
/// n-step returns or episodic memory: the trainer reads only this surface. Keep the steps in a
/// <see cref="StepTable.Stored"/> table, which holds images as bytes.
/// </summary>
public abstract class ExperienceStore : IStateful
{
    protected ExperienceStore(StoreSpec spec) => Spec = spec.Steps;

    public StepSpec Spec { get; }
    /// <summary>The one place on-policy versus off-policy is said.</summary>
    public abstract LearningMode Learning { get; }
    /// <summary>Rows 0..<see cref="Count"/>-1 of this table are valid; samplers and loss batches read them.</summary>
    public abstract StepTable Steps { get; }
    public abstract long Count { get; }
    /// <summary>
    /// The update cadence as set: new steps an update waits for, over all agents. An on-policy store may wait for more
    /// (<see cref="Rollout.UpdateSize"/>: its per-agent floor).
    /// </summary>
    public abstract int StepsPerUpdate { get; }
    public abstract void Add(StepTable closedSteps);
    /// <summary>Whether an update may run now (a replay store also waits for warm-up).</summary>
    public abstract bool Ready(in StorageStatus status);
    /// <summary>Rows an early update (preflight) needs.</summary>
    public virtual int MinimumRows => 2;
    /// <summary>After every update; <see cref="Rollout"/> clears itself here.</summary>
    public virtual void AfterUpdate() { }

    public abstract void Save(StateWriter w);
    public abstract void Load(StateReader r);
}

/// <summary>
/// The on-policy store: one rollout in arrival order, ready at <see cref="UpdateSize"/> (<see cref="StepsPerUpdate"/>, or
/// every active agent × <see cref="MinStepsPerAgent"/> when that is more), cleared after the update.
/// </summary>
public sealed class Rollout : ExperienceStore
{
    readonly int _stepsPerUpdate;
    StepTable? _steps;

    public Rollout(StoreSpec spec, int stepsPerUpdate) : base(spec)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stepsPerUpdate, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(spec.MinStepsPerAgent);
        _stepsPerUpdate = stepsPerUpdate;
        MinStepsPerAgent = spec.MinStepsPerAgent;
    }

    /// <summary>The fewest steps each active agent gives an update (<see cref="StoreSpec.MinStepsPerAgent"/>); 0 for none.</summary>
    public int MinStepsPerAgent { get; }

    /// <summary>The steps an update with <paramref name="agents"/> active agents waits for (<see cref="StepFloor.UpdateSize"/>).</summary>
    public int UpdateSize(int agents) => StepFloor.UpdateSize(_stepsPerUpdate, agents, MinStepsPerAgent);

    public override LearningMode Learning => LearningMode.OnPolicy;
    /// <summary>Made on first use, after the trainer froze the spec.</summary>
    public override StepTable Steps => _steps ??= StepTable.Stored(Spec, _stepsPerUpdate);
    public override long Count => _steps?.Count ?? 0;
    public override int StepsPerUpdate => _stepsPerUpdate;
    public override void Add(StepTable closedSteps) => Steps.Append(closedSteps);
    public override bool Ready(in StorageStatus status) => status.NewSteps >= UpdateSize(status.Agents);
    public override void AfterUpdate() => Steps.Clear();
    public override void Save(StateWriter w) => Steps.Write(w.Child("steps"));

    public override void Load(StateReader r)
    {
        var saved = StepTable.Read(r.Child("steps"));
        Steps.Clear();
        Steps.Append(saved);
    }
}

/// <summary>
/// The sequences of one batch: <see cref="Count"/> sequences of <see cref="Length"/> slots. The batch's
/// <see cref="BatchPlan.Rows"/> hold <c>Count × Length</c> store rows, sequence-major; a padded slot repeats the
/// sequence's last real row; <see cref="RealLengths"/> tells <c>LossBatch</c> which slots to drop after the unroll.
/// </summary>
public sealed record SequencePlan(int Length, int Count, ReadOnlyMemory<int> RealLengths);

/// <summary>
/// One minibatch a sampler yields: rows of <see cref="ExperienceStore.Steps"/>, optional sequences, optional
/// importance weights (prioritized replay). Backed by buffers the sampler owns and reuses.
/// </summary>
public readonly struct BatchPlan
{
    readonly ReadOnlyMemory<int> _rows;
    readonly ReadOnlyMemory<float> _weights;

    public BatchPlan(ReadOnlyMemory<int> rows, SequencePlan? sequences = null, ReadOnlyMemory<float> weights = default)
    {
        _rows = rows;
        _weights = weights;
        Sequences = sequences;
    }

    public ReadOnlySpan<int> Rows => _rows.Span;
    public SequencePlan? Sequences { get; }
    /// <summary>Importance weights, one per row; empty = all 1.</summary>
    public ReadOnlySpan<float> Weights => _weights.Span;
    public bool HasWeights => !_weights.IsEmpty;
}

/// <summary>Picks minibatches from a store; the algorithm builds and chooses its samplers.</summary>
public interface ISampler<in TStore> where TStore : ExperienceStore
{
    IEnumerable<BatchPlan> Batches(TStore store, Rng rng);
}

/// <summary>
/// Optional feedback for prioritized replay: after computing TD errors, an algorithm passes the batch's
/// <c>LossBatch.SourceRows</c> and their new priorities.
/// </summary>
public interface IPrioritySampler
{
    void UpdatePriorities(ReadOnlySpan<int> rows, ReadOnlySpan<float> priorities);
}
