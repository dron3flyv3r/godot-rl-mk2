using System;
using GodotRL.Keys;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Sac;

/// <summary><c>mean(α · log π(ã|s) − min_i Q_i(s, ã))</c>, <c>ã</c> the batch's reparameterized sample, α held fixed.</summary>
public class SacActorLoss(CriticSet critics) : LossTerm
{
    public override Metric Metric => Sac.ActorLoss;

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var q = critics.Min(b, b.Get(Sac.SampledAction));
        return (b.Get(Sac.SampledLogProb) * b.Get(Sac.CurrentAlpha) - q).Mean();
    }
}
