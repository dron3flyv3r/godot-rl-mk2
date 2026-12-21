using System;
using GodotRL.NN;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Sac;

/// <summary>
/// SAC's learned entropy temperature α, kept as <c>log α</c> (one parameter, saved as <c>log_alpha</c>), and the entropy
/// it is tuned toward. Its <see cref="Value"/> is the base value of the <c>Std.Knobs.EntropyCoef</c> knob; overriding
/// the knob fixes α and stops the tuning.
/// </summary>
public sealed class SacTemperature : Module
{
    readonly Tensor _logAlpha;

    public SacTemperature(float initialAlpha, float targetEntropy)
    {
        if (!(initialAlpha > 0f) || !float.IsFinite(initialAlpha))
            throw new ArgumentOutOfRangeException(nameof(initialAlpha), initialAlpha, "α starts above 0.");
        TargetEntropy = targetEntropy;
        _logAlpha = Param(ParamSpec.Other("log_alpha"), 1);
        using var write = _logAlpha.OpenWrite();
        write.Values[0] = MathF.Log(initialAlpha);
    }

    /// <summary>[1], trained by the α loss.</summary>
    public Tensor LogAlpha => _logAlpha;
    public float TargetEntropy { get; }
    /// <summary>The learned α now.</summary>
    public float Value => MathF.Exp(_logAlpha.Read()[0]);
    /// <summary>α as a tensor [1] with its gradient to <see cref="LogAlpha"/>.</summary>
    public Tensor Alpha() => _logAlpha.Exp();

    /// <summary><c>−mean(log α · (log π + target entropy))</c>, with the log-probabilities held fixed.</summary>
    public Tensor Loss(Tensor logProb)
    {
        ArgumentNullException.ThrowIfNull(logProb);
        return -(_logAlpha * (logProb.Detach() + TargetEntropy)).Mean();
    }
}
