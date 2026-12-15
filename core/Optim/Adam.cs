using System;
using System.Collections.Generic;
using GodotRL.Tensors;

namespace GodotRL.Optim;

/// <summary>
/// Adam (L2 weight decay) or AdamW (decoupled). Bias correction once per step in float; the fused device
/// path and the tensor-op fallback are bit-identical.
/// </summary>
public sealed class Adam : Optimizer
{
    public Adam(IReadOnlyList<Tensor> parameters, float learningRate = 3e-4f, float beta1 = 0.9f, float beta2 = 0.999f,
                float epsilon = 1e-8f, float weightDecay = 0f, bool decoupled = false) : base(parameters, learningRate) =>
        throw new NotImplementedException();

    public override void Step() => throw new NotImplementedException();
}

public static class GradClip
{
    /// <summary>Scales all gradients so their global norm is at most <paramref name="maxNorm"/>; returns the norm before clipping.</summary>
    public static float ClipGradNorm(IReadOnlyList<Tensor> parameters, float maxNorm) => throw new NotImplementedException();
}
