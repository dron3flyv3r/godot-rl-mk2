using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>Names a loss group (policy, value, …) an algorithm sums and steps separately or together.</summary>
public sealed class LossGroupKey : Key
{
    public LossGroupKey(string name, string? label = null) : base(name, label) { }

    public static readonly LossGroupKey Policy = new("policy");
    public static readonly LossGroupKey Value = new("value");
}

/// <summary>A derived per-minibatch value, computed at most once per batch.</summary>
public sealed class LossValue : Key
{
    public LossValue(string name, Func<LossBatch, Tensor>? compute = null, string? label = null) : base(name, label) => Compute = compute;

    /// <summary>The key's own function; null when the algorithm provides it.</summary>
    public Func<LossBatch, Tensor>? Compute { get; }
}

/// <summary>The built-in derived values.</summary>
public static class LossValues
{
    public static readonly LossValue LogProb = new("log_prob");
    public static readonly LossValue Entropy = new("entropy");
    public static readonly LossValue LogRatio = new("log_ratio");
    public static readonly LossValue Ratio = new("ratio");
    /// <summary>Per minibatch: <c>(a - mean) / (std + 1e-8)</c>.</summary>
    public static readonly LossValue StandardizedAdvantage = new("standardized_advantage");
    /// <summary>1 where the stored outcome is not Terminated.</summary>
    public static readonly LossValue Continues = new("continues");
}

/// <summary>
/// The lazy typed view of one minibatch. Reused; cleared per minibatch. Heads come from one cached forward
/// pass over the stored observations (and stored actions for critics that read them); a loss that needs the
/// network at other inputs (SAC's actor at freshly sampled actions) calls
/// <c>Policy.Forward(new PolicyInput(observations, sampled), ForwardContext.Updating())</c> itself.
/// <para>Over a plan with a <see cref="Data.SequencePlan"/> (a policy with memory), that forward runs step by step along
/// each sequence from the stored <c>Std.Columns.State</c> of its first row, resetting where <c>MemoryReset</c> is 1.
/// Padded slots are dropped after the unroll, so every tensor the batch returns (columns, heads, values,
/// <see cref="Weights"/>) and <see cref="SourceRows"/> hold real rows only, and a term's mean needs no mask.</para>
/// </summary>
public sealed class LossBatch
{
    internal LossBatch() { }

    public int Rows => throw new NotImplementedException();
    /// <summary>The store rows this batch was gathered from, in batch order (prioritized replay feeds TD errors back by them).</summary>
    public ReadOnlySpan<int> SourceRows => throw new NotImplementedException();
    /// <summary>Importance weights [rows] from the sampler's plan; null when the plan has none.</summary>
    public Tensor? Weights => throw new NotImplementedException();
    public Tensor Get(StepColumn<float> column) => throw new NotImplementedException();
    /// <summary>The first head read runs one forward pass (Updating); every head comes from it.</summary>
    public Tensor Get(Head head) => throw new NotImplementedException();
    public Tensor Get(LossValue value) => throw new NotImplementedException();
    /// <summary>The policy head's distribution under the stored masks and temperatures.</summary>
    public IDistribution Distribution => throw new NotImplementedException();
    public T Value<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public Tensor Pin(LossValue value) => throw new NotImplementedException();
}

/// <summary>One term of a loss: unweighted value recorded at <see cref="Metric"/>, times its coefficient.</summary>
public abstract class LossTerm
{
    public virtual LossGroupKey Group => LossGroupKey.Policy;
    public abstract Metric Metric { get; }
    public virtual IReadOnlyList<Head> Requires => [];
    public virtual IReadOnlyList<StepColumn> Reads => [];
    public virtual float Coefficient(LossBatch b) => 1f;
    /// <summary>One value, unweighted.</summary>
    public abstract Tensor Compute(LossBatch b);
}

/// <summary>Terms summed into one loss. Terms change between updates only.</summary>
public sealed class LossGroup
{
    public static readonly DiagnosticCode MissingHead = new("algorithm.missing_head");
    public static readonly DiagnosticCode MissingColumn = new("algorithm.missing_column");
    public static readonly DiagnosticCode UnknownGroup = new("algorithm.unknown_loss_group");
    public static readonly DiagnosticCode BadTerm = new("algorithm.bad_loss_term");

    internal LossGroup(LossGroupKey key) => Key = key;

    public LossGroupKey Key { get; }
    public IReadOnlyList<LossTerm> Terms => throw new NotImplementedException();
    /// <summary>Checks Requires and Reads now, once.</summary>
    public void Add(LossTerm term) => throw new NotImplementedException();
    public void Remove(LossTerm term) => throw new NotImplementedException();
    /// <summary>Σ Compute(b)·Coefficient(b); records each term's metric.</summary>
    public Tensor Sum(LossBatch b, UpdateContext ctx) => throw new NotImplementedException();
}

/// <summary>Unclipped <c>0.5 · mean((V - R)²)</c> times <see cref="Weight"/>.</summary>
public sealed class ValueLoss(float weight = 0.5f) : LossTerm
{
    public float Weight { get; set; } = weight;
    public override LossGroupKey Group => LossGroupKey.Value;
    public override Metric Metric => Std.Metrics.ValueLoss;
    public override IReadOnlyList<Head> Requires => [Std.Heads.Value];
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Return];
    public override float Coefficient(LossBatch b) => Weight;
    public override Tensor Compute(LossBatch b) => throw new NotImplementedException();
}

/// <summary><c>-coef · mean(entropy)</c>, the coefficient from <see cref="Std.Knobs.EntropyCoef"/>.</summary>
public sealed class EntropyBonus : LossTerm
{
    public override Metric Metric => Std.Metrics.Entropy;
    public override float Coefficient(LossBatch b) => -b.Value(Std.Knobs.EntropyCoef);
    public override Tensor Compute(LossBatch b) => throw new NotImplementedException();
}
