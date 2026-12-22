using System;
using System.Globalization;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Met when the mean reward of recent episodes reaches a target.
/// <para>Met once the progress reward (the mean reward of the recent episodes) reaches <see cref="Target"/>. With a
/// curriculum only a reward from the final lesson counts, unless <see cref="AnyStage"/>.</para>
/// </summary>
public sealed class RewardReached : StopCondition
{
    public RewardReached(float target, bool anyStage = false)
    {
        if (!float.IsFinite(target)) throw new ArgumentOutOfRangeException(nameof(target), target, "The target reward must be a finite number.");
        Target = target;
        AnyStage = anyStage;
    }

    /// <summary>The mean reward to reach.</summary>
    public float Target { get; }
    /// <summary>True: any lesson counts; false: only the last one.</summary>
    public bool AnyStage { get; }

    public override string? Check(TrainingContext ctx)
    {
        if (ctx.LastProgress is not { } progress || progress.Reward < Target) return null;
        if (!AnyStage && !ctx.IsInFinalStage(progress.Stage)) return null;
        return string.Create(CultureInfo.InvariantCulture, $"reached reward {progress.Reward:0.###} (target {Target:0.###})");
    }
}
