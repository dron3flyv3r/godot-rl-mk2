using System;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Sac;

/// <summary>Each critic against the soft TD target at the stored actions: <c>mean over critics of MSE(Q_i(s, a), y)</c> (½ (MSE₁ + MSE₂) for two, as SB3).</summary>
public class SacCriticLoss(CriticSet critics) : LossTerm
{
    public override LossGroupKey Group => Sac.Critic;
    public override Metric Metric => Sac.CriticLoss;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var target = b.Get(Sac.TdTarget);
        var values = critics.Each(b, b.Get(Std.Columns.Action));
        var sum = (values[0] - target).Square().Mean();
        for (int i = 1; i < values.Count; i++) sum = sum + (values[i] - target).Square().Mean();
        return values.Count == 1 ? sum : sum * (1f / values.Count);
    }
}
