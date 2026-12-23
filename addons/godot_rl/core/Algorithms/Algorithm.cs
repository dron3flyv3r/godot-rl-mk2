using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>Which action kinds an algorithm can train.</summary>
[Flags]
public enum ActionKinds { None = 0, Discrete = 1, Continuous = 2, Both = Discrete | Continuous }

/// <summary>Static facts the catalog reads without building the algorithm.</summary>
public sealed record AlgorithmTraits(string Id, string Label, IReadOnlyList<Head> Heads, IReadOnlyList<LossGroupKey> Groups,
    ActionKinds Actions, HeadCaps RequiredCaps = HeadCaps.None, bool Memory = false)
{
    /// <summary>The updates a fresh value estimate needs before a policy from a trained model may learn from it.</summary>
    public int WarmUpUpdates { get; init; } = 10;

    public static readonly DiagnosticCode UnsupportedActions = new("algorithm.unsupported_actions", Severity.Error,
        "The algorithm cannot train one kind of the agent's actions (for example choices with an algorithm for ranges only).",
        "Pick an algorithm that trains those actions (PPO and A2C train every kind; SAC trains ranges only), or change the actions.");
    public static readonly DiagnosticCode NoMemory = new("algorithm.no_memory", Severity.Error,
        "The algorithm cannot train a network with memory.",
        "Pick an algorithm that supports memory, or a network without memory layers.");

    /// <summary>Reports action branches of a kind this algorithm cannot train, and a policy with memory it cannot unroll.</summary>
    public void Check(ActionSpec actions, int stateSize, DiagnosticList diagnostics)
    {
        CheckActions(actions, diagnostics);
        CheckMemory(stateSize, diagnostics);
    }

    /// <summary>Reports action branches of a kind this algorithm cannot train; needs no action heads resolved yet.</summary>
    public void CheckActions(ActionSpec actions, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(diagnostics);
        for (int i = 0; i < actions.Branches.Count; i++)
        {
            var branch = actions.Branches[i];
            var kind = branch.Kind == ActionBranchKind.Discrete ? ActionKinds.Discrete : ActionKinds.Continuous;
            if (!Actions.HasFlag(kind))
                diagnostics.Error(UnsupportedActions, ActionSpec.PathOf(branch, i),
                    $"{Label} cannot train {kind.ToString().ToLowerInvariant()} actions.");
        }
    }

    /// <summary>Reports a policy with memory (a recurrent state of <paramref name="stateSize"/> values) this algorithm cannot unroll.</summary>
    public void CheckMemory(int stateSize, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (stateSize > 0 && !Memory)
            diagnostics.Error(NoMemory, "network", $"{Label} cannot train a network with memory (state size {stateSize}).");
    }
}

/// <summary>Rows whose step was truncated: the hook writes the bootstrap of each (value of the final observation).</summary>
public readonly ref struct TruncatedSteps
{
    readonly FinalObservationForward _forward;

    internal TruncatedSteps(StepTable table, ReadOnlySpan<int> rows, Tensor finalObservations, FinalObservationForward forward)
    {
        Table = table;
        Rows = rows;
        FinalObservations = finalObservations;
        _forward = forward;
    }

    public StepTable Table { get; }
    public ReadOnlySpan<int> Rows { get; }
    /// <summary>[rows, obs], normalized like the stored observations.</summary>
    public Tensor FinalObservations { get; }
    /// <summary>A head's output for <see cref="FinalObservations"/> (one forward, no gradient).</summary>
    public Tensor Evaluate(Head head) => _forward.Evaluate(head);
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
    internal abstract void PrepareUntyped(StepLog log);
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
    /// <summary>
    /// Before the closed steps leave the log (learner and worker alike, before <c>CutInto</c>): every agent's
    /// trajectory is still linked there (<see cref="StepLog.Next"/>) and each open step holds its stored heads,
    /// the bootstrap of the step before it. GAE writes <c>Advantage</c> and <c>Return</c> here.
    /// </summary>
    protected virtual void Prepare(StepLog log) { }
    protected abstract void Update(TStore data, UpdateContext ctx);

    /// <summary>
    /// Writes <c>Std.Columns.Action</c> for the batch, in network units (the trainer stores them and hands the agents
    /// their agent-unit values). Default: sample (deterministic actions only in inference). Override for
    /// epsilon-greedy and the like, reading a knob control kept from setup.
    /// </summary>
    protected virtual void Choose(DecisionBatch batch, IDistribution distribution, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(distribution);
        distribution.Sample(rng).CopyTo(batch.Rows.Column(Std.Columns.Action));
    }

    internal sealed override ExperienceStore CreateStoreUntyped(StoreSpec spec) => CreateStore(spec);
    internal sealed override void OnTruncatedUntyped(in TruncatedSteps steps) => OnTruncated(steps);
    internal sealed override void PrepareUntyped(StepLog log) => Prepare(log);
    internal sealed override void UpdateUntyped(ExperienceStore store, UpdateContext ctx) => Update((TStore)store, ctx);
    internal sealed override void ChooseUntyped(DecisionBatch batch, IDistribution distribution, Rng rng) => Choose(batch, distribution, rng);
}
