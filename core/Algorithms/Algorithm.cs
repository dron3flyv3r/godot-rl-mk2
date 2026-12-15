using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Optim;
using GodotRL.Policies;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>Which action kinds an algorithm can train.</summary>
[Flags]
public enum ActionKinds { None = 0, Discrete = 1, Continuous = 2, Both = Discrete | Continuous }

/// <summary>Static facts the catalog reads without building the algorithm.</summary>
public sealed record AlgorithmTraits(string Id, string Label, IReadOnlyList<Head> Heads, IReadOnlyList<LossGroupKey> Groups,
    ActionKinds Actions, HeadCaps RequiredCaps = HeadCaps.None, bool Memory = false)
{
    public static readonly DiagnosticCode UnsupportedActions = new("algorithm.unsupported_actions");
    public static readonly DiagnosticCode NoMemory = new("algorithm.no_memory");

    public void Check(ActionSpec actions, int stateSize, DiagnosticList diagnostics) => throw new NotImplementedException();
}

/// <summary>Built by the trainer; valid during the algorithm's constructor only.</summary>
public sealed class AlgorithmSetup
{
    public static readonly DiagnosticCode Sealed = new("algorithm.setup_sealed");

    internal AlgorithmSetup() { }

    public PolicyModel Policy => throw new NotImplementedException();
    public ActionLayout Actions => throw new NotImplementedException();
    public Device Device => throw new NotImplementedException();
    public Rng Rng => throw new NotImplementedException();
    /// <summary>Blocks declare their columns here.</summary>
    public StepSpec Steps { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public StateTree State => throw new NotImplementedException();
    public Optimizer Optimizer(string name, OptimizerSettings settings, IReadOnlyList<Tensor> parameters) => throw new NotImplementedException();
    public LossGroup LossGroup(LossGroupKey key, params LossTerm[] defaults) => throw new NotImplementedException();
    public void Provide(LossValue value, Func<LossBatch, Tensor> compute) => throw new NotImplementedException();
    public ISampler<ExperienceStore> Minibatches() => throw new NotImplementedException();
}

/// <summary>Rows whose step was truncated: the hook writes the bootstrap of each (value of the final observation).</summary>
public readonly ref struct TruncatedSteps
{
    internal TruncatedSteps(StepTable table, ReadOnlySpan<int> rows, Tensor finalObservations)
    {
        Table = table;
        Rows = rows;
        FinalObservations = finalObservations;
    }

    public StepTable Table { get; }
    public ReadOnlySpan<int> Rows { get; }
    /// <summary>[rows, obs], normalized like the stored observations.</summary>
    public Tensor FinalObservations { get; }
    /// <summary>A head's output for <see cref="FinalObservations"/> (one forward, no gradient).</summary>
    public Tensor Evaluate(Head head) => throw new NotImplementedException();
}

/// <summary>One update's helpers.</summary>
public sealed class UpdateContext
{
    internal UpdateContext() { }

    public Rng Rng => throw new NotImplementedException();
    public TrainingClock Clock => throw new NotImplementedException();
    /// <summary>One reused batch per minibatch, each in its own arena scope.</summary>
    public IEnumerable<LossBatch> Batches(ExperienceStore store, ISampler<ExperienceStore> sampler, int batchSize) => throw new NotImplementedException();
    public LossBatch All(ExperienceStore store) => throw new NotImplementedException();
    /// <summary>Learning rate (knob, else schedule), zero, backward, clip, step; records the gradient norm.</summary>
    public void Step(Tensor loss, Optimizer optimizer) => throw new NotImplementedException();
    /// <summary>A knob's value, frozen at the start of the update.</summary>
    public T Value<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public void Record(Metric metric, float value) => throw new NotImplementedException();
    public void Record(Metric metric, Tensor value) => throw new NotImplementedException();
    /// <summary>Ends the update early (PPO's KL stop).</summary>
    public void Stop(string reason) => throw new NotImplementedException();
    public bool Stopped => throw new NotImplementedException();
}

/// <summary>
/// The non-generic face of an algorithm: what <see cref="AlgorithmTrainer"/> drives. Subclass
/// <see cref="Algorithm{TConfig,TStore}"/>, not this.
/// </summary>
public abstract class Algorithm
{
    private protected Algorithm() { }

    internal abstract ExperienceStore CreateStoreUntyped(StoreSpec spec);
    internal abstract void OnTruncatedUntyped(in TruncatedSteps steps);
    internal abstract void PrepareUntyped(ExperienceStore store);
    internal abstract void UpdateUntyped(ExperienceStore store, UpdateContext ctx);
    internal abstract void ChooseUntyped(DecisionBatch batch, IDistribution distribution, Rng rng);
}

/// <summary>
/// An algorithm: its config, its store, and four hooks. Setup is the constructor (fields readonly); traits are
/// a <c>public static readonly AlgorithmTraits Traits</c> the catalog reads.
/// </summary>
public abstract class Algorithm<TConfig, TStore> : Algorithm where TConfig : AlgorithmConfig where TStore : ExperienceStore
{
    protected Algorithm(TConfig config) => Config = config;

    public TConfig Config { get; }

    protected abstract TStore CreateStore(StoreSpec spec);
    protected virtual void OnTruncated(in TruncatedSteps steps) { }
    protected virtual void Prepare(TStore store) { }
    protected abstract void Update(TStore data, UpdateContext ctx);
    /// <summary>Default: sample (deterministic actions only in inference).</summary>
    protected virtual void Choose(DecisionBatch batch, IDistribution distribution, Rng rng) => throw new NotImplementedException();

    internal sealed override ExperienceStore CreateStoreUntyped(StoreSpec spec) => CreateStore(spec);
    internal sealed override void OnTruncatedUntyped(in TruncatedSteps steps) => OnTruncated(steps);
    internal sealed override void PrepareUntyped(ExperienceStore store) => Prepare((TStore)store);
    internal sealed override void UpdateUntyped(ExperienceStore store, UpdateContext ctx) => Update((TStore)store, ctx);
    internal sealed override void ChooseUntyped(DecisionBatch batch, IDistribution distribution, Rng rng) => Choose(batch, distribution, rng);
}

/// <summary>
/// The <see cref="ITrainer"/> for every <see cref="Algorithm"/>: builds the policy, the algorithm (through its
/// <see cref="Discovery.AlgorithmKind"/>), the store and transforms; writes log-probs and stored heads at decisions.
/// </summary>
public sealed class AlgorithmTrainer : ITrainer
{
    public AlgorithmTrainer(AlgorithmConfig config, TrainerContext context) => throw new NotImplementedException();

    public Algorithm Algorithm => throw new NotImplementedException();
    public PolicyModel Policy => throw new NotImplementedException();
    public KnobSet Knobs => throw new NotImplementedException();

    public bool ReadyToUpdate => throw new NotImplementedException();
    public UpdateInfo Update() => throw new NotImplementedException();
    public void Decide(DecisionBatch batch) => throw new NotImplementedException();
    public void RemoveAgent(int agentId) => throw new NotImplementedException();
    public long TotalSteps => throw new NotImplementedException();
    public int UpdateCount => throw new NotImplementedException();
    public Models.PolicySignature Signature => throw new NotImplementedException();
    public PolicySnapshot Snapshot() => throw new NotImplementedException();
    public Models.ModelFile Export(Models.ModelLevel level = Models.ModelLevel.Final) => throw new NotImplementedException();
    public StateTree State => throw new NotImplementedException();
    public void Load(PolicySnapshot snapshot) => throw new NotImplementedException();
    public StepTable TakeSteps() => throw new NotImplementedException();
    public void AddSteps(StepTable steps) => throw new NotImplementedException();
    public int PendingSteps => throw new NotImplementedException();
    public int StepsPerUpdate => throw new NotImplementedException();
    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public LossGroup? TryLossGroup(LossGroupKey key) => throw new NotImplementedException();
    public void Dispose() { }
}
