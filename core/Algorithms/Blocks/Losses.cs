using System;
using System.Collections.Generic;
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
    /// <summary>[rows]: log-probability of the stored actions under the current policy.</summary>
    public static readonly LossValue LogProb = new("log_prob");
    /// <summary>[rows]: the current policy's entropy.</summary>
    public static readonly LossValue Entropy = new("entropy");
    /// <summary>[rows]: <see cref="LogProb"/> minus the log-probability stored at acting time.</summary>
    public static readonly LossValue LogRatio = new("log_ratio");
    public static readonly LossValue Ratio = new("ratio");
    /// <summary>Per minibatch: <c>(a - mean) / (std + 1e-8)</c>.</summary>
    public static readonly LossValue StandardizedAdvantage = new("standardized_advantage");
    /// <summary>1 where the stored outcome is not Terminated.</summary>
    public static readonly LossValue Continues = new("continues");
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
    public static readonly DiagnosticCode MissingHead = new("algorithm.missing_head", Severity.Error,
        "A loss term needs a network head the policy does not have.",
        "Declare the head in the algorithm's traits, or remove the term (in code that extends GodotRL).");
    public static readonly DiagnosticCode MissingColumn = new("algorithm.missing_column", Severity.Error,
        "A loss term or block reads a step column no part declares.",
        "Declare the column in the algorithm's setup, or remove the term (in code that extends GodotRL).");
    public static readonly DiagnosticCode UnknownGroup = new("algorithm.unknown_loss_group", Severity.Error,
        "A loss term adds to a loss group the algorithm does not have.",
        "Add the term to one of the algorithm's loss groups (the algorithm's settings list them).");
    public static readonly DiagnosticCode BadTerm = new("algorithm.bad_loss_term", Severity.Error,
        "A loss term returned no value or more than one, or changed during an update.",
        "Return one value from the loss term (call Mean() or Sum()) and change terms between updates (in code that extends GodotRL).");

    readonly AlgorithmHost _host;
    readonly List<LossTerm> _terms = new();

    internal LossGroup(LossGroupKey key, AlgorithmHost host)
    {
        Key = key;
        _host = host;
    }

    public LossGroupKey Key { get; }
    public IReadOnlyList<LossTerm> Terms => _terms;

    /// <summary>Checks Requires and Reads now, once.</summary>
    public void Add(LossTerm term)
    {
        ArgumentNullException.ThrowIfNull(term);
        RefuseDuringUpdate(term);
        string path = Key.Name + "." + term.GetType().Name;
        if (!term.Group.Equals(Key))
            throw DiagnosticException.Of(UnknownGroup, path, $"{term.GetType().Name} adds to the '{term.Group.Name}' group, not '{Key.Name}'.");
        foreach (var head in term.Requires)
            if (!_host.HasHead(head))
                throw DiagnosticException.Of(MissingHead, path, $"{term.GetType().Name} needs the head '{head.Name}', which the policy does not have.");
        foreach (var column in term.Reads)
            if (!_host.Steps.Has(column))
                throw DiagnosticException.Of(MissingColumn, path, $"{term.GetType().Name} reads the column '{column.Name}', which no part declares.");
        _terms.Add(term);
    }

    public void Remove(LossTerm term)
    {
        ArgumentNullException.ThrowIfNull(term);
        RefuseDuringUpdate(term);
        _terms.Remove(term);
    }

    /// <summary>Σ Compute(b)·Coefficient(b); records each term's metric (kept only when the batch's step runs).</summary>
    public Tensor Sum(LossBatch b, UpdateContext ctx)
    {
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(ctx);
        Tensor? loss = null;
        try
        {
            foreach (var term in _terms)
            {
                var value = term.Compute(b)
                            ?? throw DiagnosticException.Of(BadTerm, term.GetType().Name, $"{term.GetType().Name} returned no value.");
                if (value.Size != 1)
                    throw DiagnosticException.Of(BadTerm, term.GetType().Name,
                        $"{term.GetType().Name} returned {value.Size} values; a loss term returns one (call Mean() or Sum()).");
                ctx.RecordPending(term.Metric, value.Item());
                float coefficient = term.Coefficient(b);
                var weighted = coefficient == 1f ? value : value * coefficient;
                loss = loss is null ? weighted : loss + weighted;
            }
        }
        catch
        {
            ctx.DiscardPending();
            throw;
        }
        return loss ?? throw DiagnosticException.Of(BadTerm, Key.Name, $"The loss group '{Key.Name}' has no terms.");
    }

    void RefuseDuringUpdate(LossTerm term)
    {
        if (_host.Updating)
            throw DiagnosticException.Of(BadTerm, Key.Name + "." + term.GetType().Name, "Loss terms change between updates, not during one.");
    }
}

/// <summary>Unclipped <c>mean((V - R)²)</c> times <see cref="Weight"/> (PPO's value coefficient, 0.5 by default).</summary>
public sealed class ValueLoss(float weight = 0.5f) : LossTerm
{
    public float Weight { get; set; } = weight;
    public override LossGroupKey Group => LossGroupKey.Value;
    public override Metric Metric => Std.Metrics.ValueLoss;
    public override IReadOnlyList<Head> Requires => [Std.Heads.Value];
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Return];
    public override float Coefficient(LossBatch b) => Weight;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return (b.Get(Std.Heads.Value).Reshape(b.Rows) - b.Get(Std.Columns.Return)).Square().Mean();
    }
}

/// <summary><c>-coef · mean(entropy)</c>, the coefficient from <see cref="Std.Knobs.EntropyCoef"/>.</summary>
public sealed class EntropyBonus : LossTerm
{
    public override Metric Metric => Std.Metrics.Entropy;
    public override float Coefficient(LossBatch b) => -b.Value(Std.Knobs.EntropyCoef);
    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return b.Get(LossValues.Entropy).Mean();
    }
}
