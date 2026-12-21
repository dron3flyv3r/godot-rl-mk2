using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.A2c;

/// <summary>
/// The plain policy gradient <c>-mean(log π(a|s) · A)</c>; A is the stored advantage, standardized over the batch
/// when <see cref="Standardize"/> is set.
/// </summary>
public sealed class A2cPolicyLoss(bool standardize = false) : LossTerm
{
    public bool Standardize { get; } = standardize;
    public override Metric Metric => Std.Metrics.PolicyLoss;
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Advantage];

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var advantages = Standardize ? b.Get(LossValues.StandardizedAdvantage) : b.Get(Std.Columns.Advantage);
        return -(b.Get(LossValues.LogProb) * advantages).Mean();
    }
}
