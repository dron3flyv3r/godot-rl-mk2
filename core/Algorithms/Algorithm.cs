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

/// <summary>
/// What an algorithm's constructor gets, valid during the constructor only (afterwards every member throws
/// <see cref="Sealed"/>). Everything an algorithm offers the session is declared here: columns, optimizers,
/// loss groups, provided loss values, knobs and stateful parts.
/// </summary>
public sealed class AlgorithmSetup
{
    public static readonly DiagnosticCode Sealed = new("algorithm.setup_sealed");

    internal AlgorithmSetup() { }

    public PolicyModel Policy => throw new NotImplementedException();
    public ActionLayout Actions => throw new NotImplementedException();
    public Device Device => throw new NotImplementedException();
    /// <summary>The algorithm's own stream (<c>algorithm</c>).</summary>
    public Rng Rng => throw new NotImplementedException();
    /// <summary>Open: blocks declare their columns here; the trainer freezes it after the store is created.</summary>
    public StepSpec Steps => throw new NotImplementedException();
    /// <summary>Where the algorithm registers its stateful parts (target networks, a learned temperature).</summary>
    public StateTree State => throw new NotImplementedException();
    /// <summary>The trainer's knobs; <see cref="Knob"/> declares one.</summary>
    public KnobSet Knobs => throw new NotImplementedException();

    /// <summary>
    /// Offers a live float hyperparameter with <paramref name="schedule"/> as its base value (read at the
    /// session's clock). Keep the control: <c>Update</c> reads it through <see cref="UpdateContext.Value{T}"/>,
    /// <c>Choose</c> through <see cref="KnobControl{T}.Value"/> (DQN's epsilon).
    /// </summary>
    public KnobControl<float> Knob(Knob<float> knob, Schedule schedule) => throw new NotImplementedException();
    public KnobControl<T> Knob<T>(Knob<T> knob, Func<TrainingClock, T> baseValue) where T : unmanaged, IComparable<T> =>
        throw new NotImplementedException();

    /// <summary>
    /// An optimizer over <paramref name="parameters"/>, registered in <see cref="State"/> under
    /// <paramref name="name"/>. The first one also declares <c>Std.Knobs.LearningRate</c> over
    /// <c>settings.LearningRate</c>.
    /// </summary>
    public Optimizer Optimizer(string name, OptimizerSettings settings, IReadOnlyList<Tensor> parameters) => throw new NotImplementedException();
    public LossGroup LossGroup(LossGroupKey key, params LossTerm[] defaults) => throw new NotImplementedException();
    public void Provide(LossValue value, Func<LossBatch, Tensor> compute) => throw new NotImplementedException();
    /// <summary>
    /// Row minibatches of <paramref name="batchSize"/> (a <see cref="ShuffleSampler"/>). A policy with memory
    /// (<c>Policy.State.Size &gt; 0</c>) needs sequence minibatches; that sampler arrives with the memory feature.
    /// </summary>
    public ISampler<ExperienceStore> Minibatches(int batchSize) => throw new NotImplementedException();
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
    /// <summary>One reused lazy batch per plan the sampler yields, each in its own arena scope.</summary>
    public IEnumerable<LossBatch> Batches<TStore>(TStore store, ISampler<TStore> sampler) where TStore : ExperienceStore =>
        throw new NotImplementedException();
    public LossBatch All(ExperienceStore store) => throw new NotImplementedException();
    /// <summary>Learning rate (the knob's value), zero, backward, clip, step; records the gradient norm.</summary>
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
    /// <summary>
    /// Writes <c>Std.Columns.Action</c> for the batch. Default: sample (deterministic actions only in
    /// inference). Override for epsilon-greedy and the like, reading a knob control kept from setup.
    /// </summary>
    protected virtual void Choose(DecisionBatch batch, IDistribution distribution, Rng rng) => throw new NotImplementedException();

    internal sealed override ExperienceStore CreateStoreUntyped(StoreSpec spec) => CreateStore(spec);
    internal sealed override void OnTruncatedUntyped(in TruncatedSteps steps) => OnTruncated(steps);
    internal sealed override void PrepareUntyped(ExperienceStore store) => Prepare((TStore)store);
    internal sealed override void UpdateUntyped(ExperienceStore store, UpdateContext ctx) => Update((TStore)store, ctx);
    internal sealed override void ChooseUntyped(DecisionBatch batch, IDistribution distribution, Rng rng) => Choose(batch, distribution, rng);
}

/// <summary>
/// The <see cref="ITrainer"/> for every <see cref="Algorithm"/>. Reads only <see cref="AlgorithmConfig"/>'s base
/// members, so a new algorithm needs no change here.
/// <para>Build: policy from <c>config.Policy</c>, else <c>context.Network</c>, else <c>config.DefaultNetwork</c>;
/// transforms = an <see cref="ObservationNormalizer"/> when <c>NormalizeObservations</c>, then
/// <c>config.Transforms</c>, then <c>context.Transforms</c>; the algorithm through its <see cref="Discovery.AlgorithmKind"/>;
/// each transform's <c>Declare</c>; the store (<c>CreateStore</c>); then the step spec freezes and transforms
/// get <c>Setup</c>. When <c>Policy.State.Size &gt; 0</c> the spec also holds <c>Std.Columns.State</c> and
/// <c>Std.Columns.MemoryReset</c>, written at every decision.</para>
/// <para>One decision tick (<see cref="Decide"/>), in this order: 1 each <see cref="ObservationTransform"/>
/// observes the batch's <c>Observation</c> then <c>FinalObservation</c>; 2 the log closes each row with an
/// outcome (reward, outcome, and <c>Std.Columns.NextObservation</c> when the spec has it: the next decision's
/// observation on a continued step, the final observation on a truncated one), truncated rows go to
/// <c>OnTruncated</c>; 3 the rows closed this tick go to each transform's <c>OnSteps</c>; 4 policy forward and
/// <c>Choose</c>; 5 the log opens the new rows (observation, action, mask, settings, stored heads, state).</para>
/// <para>One update (<see cref="Update"/>), when <c>store.Ready(status)</c>: <c>Prepare</c>, cut the log into the
/// store, add waiting fragments, each transform's <c>OnUpdate</c> with the new steps, the algorithm's
/// <c>Update</c>, <c>store.AfterUpdate()</c>. A worker cuts a fragment instead and never updates.</para>
/// </summary>
public sealed class AlgorithmTrainer : ITrainer
{
    public AlgorithmTrainer(AlgorithmConfig config, TrainerContext context) => throw new NotImplementedException();

    public Algorithm Algorithm => throw new NotImplementedException();
    public PolicyModel Policy => throw new NotImplementedException();
    public KnobSet Knobs => throw new NotImplementedException();

    /// <summary><c>store.Ready(new StorageStatus(newSteps, store.Count, UpdateCount))</c>.</summary>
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
    /// <summary>The store's cadence.</summary>
    public int StepsPerUpdate => throw new NotImplementedException();
    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public LossGroup? TryLossGroup(LossGroupKey key) => throw new NotImplementedException();
    public void Dispose() { }
}
