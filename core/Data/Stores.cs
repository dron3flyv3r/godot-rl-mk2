using System;
using System.Collections.Generic;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Data;

/// <summary>On-policy (collect, update, discard) or off-policy (replay). Said once, by the store.</summary>
public enum LearningMode : byte { OnPolicy, OffPolicy }

/// <summary>What a store is built from: the step spec (open until the trainer freezes it), agents, its own rng stream.</summary>
public sealed record StoreSpec(StepSpec Steps, int Agents, Rng Rng);

/// <summary>What <see cref="ExperienceStore.Ready"/> reads: steps added since the last update, rows held, updates done.</summary>
public readonly record struct StorageStatus(int NewSteps, long Stored, int Updates);

/// <summary>
/// One decision tick for all agents: observation, mask and settings rows going in, action and stored-head rows
/// coming out. Reused between ticks.
/// </summary>
public sealed class DecisionBatch
{
    public DecisionBatch(StepSpec spec, int agents) => throw new NotImplementedException();
    public StepTable Rows => throw new NotImplementedException();
    public int Agents => throw new NotImplementedException();
}

/// <summary>
/// The acting side's record of each agent's trajectory: open and closed steps in the order they happened,
/// with the row of the same agent's next step. <c>Algorithm.Prepare</c> reads whole trajectories here (GAE)
/// before the trainer cuts the closed rows into the store (learner) or a fragment (worker).
/// </summary>
public sealed class StepLog
{
    public StepLog(StepSpec spec, int agents, int capacity) => throw new NotImplementedException();

    /// <summary>Open and closed rows, in the order they happened.</summary>
    public StepTable Steps => throw new NotImplementedException();
    public int ClosedCount => throw new NotImplementedException();
    /// <summary>The agent's open row; -1 when it has none.</summary>
    public int OpenRowOf(int agent) => throw new NotImplementedException();
    /// <summary>
    /// The same agent's next row after a continued step (open or closed); -1 after a terminated or truncated step.
    /// An open row's stored heads (<c>Std.Heads.Value</c>) are the bootstrap of the step before it.
    /// </summary>
    public int Next(int row) => throw new NotImplementedException();
    public bool IsClosed(int row) => throw new NotImplementedException();

    internal void Open(DecisionBatch batch, ReadOnlySpan<int> rows) => throw new NotImplementedException();
    /// <summary>
    /// Closes the agent's open step. <paramref name="nextObservation"/> is written to
    /// <c>Std.Columns.NextObservation</c> when the spec has it, empty otherwise.
    /// </summary>
    internal void Close(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> nextObservation) =>
        throw new NotImplementedException();
    /// <summary>
    /// The agent left: its open row stays linked (its stored value still bootstraps the step before it) and is
    /// discarded at the next cut instead of being kept.
    /// </summary>
    internal void Drop(int agent) => throw new NotImplementedException();
    /// <summary>Closed rows out (one gather), open rows compacted to the front.</summary>
    internal void CutInto(StepTable closed) => throw new NotImplementedException();
}

/// <summary>
/// A store of experience an algorithm samples from. Subclass it outside the plugin for prioritized replay,
/// n-step returns or episodic memory: the trainer reads only this surface.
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
    /// <summary>The update cadence: new steps an update waits for (a worker sizes its fragments by it).</summary>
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

/// <summary>The on-policy store: one rollout in arrival order, ready at <see cref="StepsPerUpdate"/>, cleared after the update.</summary>
public sealed class Rollout : ExperienceStore
{
    public Rollout(StoreSpec spec, int stepsPerUpdate) : base(spec) => throw new NotImplementedException();

    public override LearningMode Learning => LearningMode.OnPolicy;
    public override StepTable Steps => throw new NotImplementedException();
    public override long Count => throw new NotImplementedException();
    public override int StepsPerUpdate => throw new NotImplementedException();
    public override void Add(StepTable closedSteps) => throw new NotImplementedException();
    public override bool Ready(in StorageStatus status) => throw new NotImplementedException();
    public override void AfterUpdate() => throw new NotImplementedException();
    public override void Save(StateWriter w) => throw new NotImplementedException();
    public override void Load(StateReader r) => throw new NotImplementedException();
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

/// <summary>
/// Whole sequences for policies with memory: rows grouped by (<c>Std.Columns.Source</c>, <c>Std.Columns.Agent</c>) in
/// store order, cut at episode starts (<c>MemoryReset</c>) and every <see cref="Length"/> rows, shuffled,
/// <see cref="PerBatch"/> sequences per <see cref="BatchPlan"/> (with a <see cref="SequencePlan"/>). Works for a
/// policy without memory too; <c>perBatch = int.MaxValue</c> yields every sequence in one batch (A2C).
/// </summary>
public sealed class SequenceSampler(int length, int perBatch) : ISampler<ExperienceStore>
{
    public static readonly Diagnostics.DiagnosticCode FewSequencesPerBatch = new("data.few_sequences_per_batch");

    public int Length { get; } = length;
    public int PerBatch { get; } = perBatch;
    public IEnumerable<BatchPlan> Batches(ExperienceStore store, Rng rng) => throw new NotImplementedException();
    /// <summary>Warns when a batch would hold fewer than two sequences.</summary>
    public void Check(int stepsPerUpdate, Diagnostics.DiagnosticList diagnostics) => throw new NotImplementedException();
}

/// <summary>One epoch of row batches (a Fisher-Yates shuffle, carried over between epochs); the last may be short.</summary>
public sealed class ShuffleSampler(int batchSize, bool shuffle = true) : ISampler<ExperienceStore>
{
    public int BatchSize { get; } = batchSize;
    public bool Shuffle { get; } = shuffle;
    public IEnumerable<BatchPlan> Batches(ExperienceStore store, Rng rng) => throw new NotImplementedException();
}
