using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Data;

/// <summary>On-policy (collect, update, discard) or off-policy (replay).</summary>
public enum LearningMode : byte { OnPolicy, OffPolicy }

/// <summary>What a store needs: step columns, agents, capacity.</summary>
public sealed record StoreSpec(StepSpec Steps, int Agents, int Capacity);

/// <summary>Whether a store can be updated from.</summary>
public readonly record struct StorageStatus(int Rows, bool Ready);

/// <summary>
/// One decision tick for all agents: observation, mask and settings rows going in, action and head rows coming
/// out. Reused between ticks.
/// </summary>
public sealed class DecisionBatch
{
    public DecisionBatch(StepSpec spec, int agents) => throw new NotImplementedException();
    public StepTable Rows => throw new NotImplementedException();
    public int Agents => throw new NotImplementedException();
}

/// <summary>Per-agent step log: rows appended as each step closes, in agent order, with episode starts.</summary>
public sealed class StepLog
{
    public StepLog(StepSpec spec, int agents, int capacity) => throw new NotImplementedException();
    public StepTable Table => throw new NotImplementedException();
    /// <summary>Row of agent <paramref name="agent"/>'s open step.</summary>
    public int Open(int agent) => throw new NotImplementedException();
    public void Close(int agent, float reward, Training.StepOutcome outcome) => throw new NotImplementedException();
}

/// <summary>A store of experience the algorithm samples from.</summary>
public abstract class ExperienceStore : IStateful
{
    public abstract StepSpec Spec { get; }
    public abstract StorageStatus Status { get; }
    public abstract void Append(StepTable steps);
    public abstract void Clear();
    public abstract void Save(StateWriter w);
    public abstract void Load(StateReader r);
}

/// <summary>The on-policy store: <c>[steps, agents]</c> rows, cleared after each update.</summary>
public sealed class Rollout : ExperienceStore
{
    public Rollout(StoreSpec spec) => throw new NotImplementedException();

    public int Steps => throw new NotImplementedException();
    public int Agents => throw new NotImplementedException();
    public StepTable Table => throw new NotImplementedException();
    public override StepSpec Spec => throw new NotImplementedException();
    public override StorageStatus Status => throw new NotImplementedException();
    /// <summary>Row index of step <paramref name="t"/> of agent <paramref name="agent"/>.</summary>
    public int RowOf(int t, int agent) => throw new NotImplementedException();
    public override void Append(StepTable steps) => throw new NotImplementedException();
    public override void Clear() => throw new NotImplementedException();
    public override void Save(StateWriter w) => throw new NotImplementedException();
    public override void Load(StateReader r) => throw new NotImplementedException();
}

/// <summary>Minibatch row indices for one epoch.</summary>
public sealed class BatchPlan
{
    public BatchPlan(ReadOnlyMemory<int> indices, int batchSize)
    {
        Indices = indices;
        BatchSize = batchSize;
    }

    public ReadOnlyMemory<int> Indices { get; }
    public int BatchSize { get; }
    public int Count => (Indices.Length + BatchSize - 1) / BatchSize;
    public ReadOnlyMemory<int> Batch(int i) => Indices.Slice(i * BatchSize, Math.Min(BatchSize, Indices.Length - i * BatchSize));
}

/// <summary>Seam for memory: minibatches of whole sequences.</summary>
public sealed record SequencePlan(BatchPlan Starts, int Length);

/// <summary>Picks minibatches from a store.</summary>
public interface ISampler<in TStore> where TStore : ExperienceStore
{
    BatchPlan Plan(TStore store, int batchSize, Rng rng);
}

/// <summary>Seam for prioritized replay.</summary>
public interface IPrioritySampler
{
    void UpdatePriorities(ReadOnlySpan<int> rows, ReadOnlySpan<float> priorities);
}

/// <summary>A Fisher-Yates shuffle of all rows, cut into minibatches; the last one may be short.</summary>
public sealed class ShuffleSampler : ISampler<ExperienceStore>
{
    public BatchPlan Plan(ExperienceStore store, int batchSize, Rng rng) => throw new NotImplementedException();
}
