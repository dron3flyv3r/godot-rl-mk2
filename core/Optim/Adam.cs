using System;
using System.Collections.Generic;
using GodotRL.Devices;
using GodotRL.Tensors;

namespace GodotRL.Optim;

/// <summary>
/// Adam (L2 weight decay) or AdamW (decoupled). Bias correction once per step in float; the fused device
/// path and the tensor-op fallback are bit-identical.
/// </summary>
public sealed class Adam : Optimizer
{
    readonly Tensor[] _m, _v;

    public Adam(IReadOnlyList<Tensor> parameters, float learningRate = 3e-4f, float beta1 = 0.9f, float beta2 = 0.999f,
                float epsilon = 1e-8f, float weightDecay = 0f, bool decoupled = false) : base(parameters, learningRate)
    {
        Beta1 = beta1;
        Beta2 = beta2;
        Epsilon = epsilon;
        WeightDecay = weightDecay;
        Decoupled = decoupled;
        _m = Slot("m");
        _v = Slot("v");
    }

    public float Beta1 { get; }
    public float Beta2 { get; }
    public float Epsilon { get; }
    public float WeightDecay { get; set; }
    /// <summary>AdamW: weight decay applied to the weights, not added to the gradient.</summary>
    public bool Decoupled { get; }

    public override void Step()
    {
        StepCount++;
        var args = new AdamStepArgs(LearningRate, Beta1, Beta2, Epsilon,
                                    1f - MathF.Pow(Beta1, StepCount), 1f - MathF.Pow(Beta2, StepCount), WeightDecay, Decoupled);
        var parameters = Parameters;
        for (int i = 0; i < parameters.Count; i++)
        {
            var p = parameters[i];
            if (p.Grad is not { } grad) continue;
            CheckDevice(i, _m[i]);
            if (p.Device is IFusedAdam fused) fused.AdamStep(p, grad, _m[i], _v[i], args);
            else StepInTensorOps(p, grad, _m[i], _v[i], args);
        }
    }

    /// <summary>The fused loop's arithmetic, one tensor op per operation in the same order.</summary>
    internal static void StepInTensorOps(Tensor w, Tensor g, Tensor m, Tensor v, in AdamStepArgs a)
    {
        using var _ = Autograd.NoGrad();
        var grad = a.WeightDecay != 0f && !a.Decoupled ? g + w * a.WeightDecay : g;
        var m1 = m * a.Beta1 + grad * (1f - a.Beta1);
        var v1 = v * a.Beta2 + grad * (1f - a.Beta2) * grad;
        m.CopyFrom(m1);
        v.CopyFrom(v1);
        var mHat = m1 / Tensor.From(w.Device, [a.BiasCorrection1]);
        var vHat = v1 / Tensor.From(w.Device, [a.BiasCorrection2]);
        var decayed = a.Decoupled && a.WeightDecay != 0f ? w - w * (a.LearningRate * a.WeightDecay) : w;
        w.CopyFrom(decayed - mHat * a.LearningRate / (vHat.Sqrt() + a.Epsilon));
    }
}

public static class GradClip
{
    /// <summary>Scales all gradients so their global norm is at most <paramref name="maxNorm"/>; returns the norm before clipping.</summary>
    public static float ClipGradNorm(IReadOnlyList<Tensor> parameters, float maxNorm)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        double total = 0;
        for (int i = 0; i < parameters.Count; i++)
            if (parameters[i].Grad is { } g) total = g.Device.SumSquares(g.Storage, total);
        float norm = (float)Math.Sqrt(total);
        if (norm > maxNorm)
        {
            var scale = OpArgs.Affine(maxNorm / (norm + 1e-6f), 0f);
            for (int i = 0; i < parameters.Count; i++)
                if (parameters[i].Grad is { } g) g.Device.Map(Ops.Affine, g.Storage, g.Storage, scale);
        }
        return norm;
    }
}
