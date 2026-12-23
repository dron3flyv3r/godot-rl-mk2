using System;
using System.Globalization;
using GodotRL.Diagnostics;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Met when a self-play run's rating reaches a target.
/// <para>Met once the newest policy's rating reaches <see cref="Target"/>. A run that is not rated never meets it, which is reported once.</para>
/// </summary>
public sealed class RatingReached : StopCondition
{
    public RatingReached(float target)
    {
        if (!float.IsFinite(target)) throw new ArgumentOutOfRangeException(nameof(target), target, "The target rating must be a finite number.");
        Target = target;
    }

    /// <summary>The rating to reach.</summary>
    public float Target { get; }

    public override string? Check(TrainingContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        if (ctx.LastProgress is not { } progress) return null;
        if (progress.Rating is not { } rating)
        {
            RLLog.WarnOnce(StopCodes.NotRated, $"'{ctx.Behavior}' has no rating, so it never stops at {Target.ToString("0", CultureInfo.InvariantCulture)}.", ctx.Behavior);
            return null;
        }
        return rating < Target ? null : string.Create(CultureInfo.InvariantCulture, $"reached rating {rating:0} (target {Target:0})");
    }
}
