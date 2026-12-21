using GodotRL.Keys;

namespace GodotRL.Optim;

/// <summary>
/// One optimizer of an algorithm, declared once beside it: the name its state is saved under, the metric that
/// records its gradient norm, and the knob (if any) that changes its learning rate while training. Each slot has its
/// own metric, so an algorithm with several optimizers shows their norms apart.
/// </summary>
public sealed record OptimizerSlot(string StateName, Metric GradNorm, Knob<float>? LearningRate = null)
{
    /// <summary>
    /// The only optimizer of an algorithm (PPO, A2C): saved as <c>optimizer</c>, clipped into <c>train/grad_norm</c>, and
    /// following <c>Std.Knobs.LearningRate</c>.
    /// </summary>
    public static readonly OptimizerSlot Main = new("optimizer", Std.Metrics.GradNorm, Std.Knobs.LearningRate);
}
