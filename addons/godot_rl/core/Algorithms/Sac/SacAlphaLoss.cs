using System;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Sac;

/// <summary><c>−mean(log α · (log π(ã|s) + target entropy))</c> over the batch's fresh sample; steps α only.</summary>
public class SacAlphaLoss(SacTemperature temperature) : LossTerm
{
    public override LossGroupKey Group => Sac.Alpha;
    public override Metric Metric => Sac.AlphaLoss;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        return temperature.Loss(b.Get(Sac.SampledLogProb));
    }
}
