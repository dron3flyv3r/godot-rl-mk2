using System;
using System.Globalization;

namespace GodotRL.Training.Stopping;

/// <summary>
/// Met after a number of minutes of real time.
/// <para>Met once the session has run for <see cref="Minutes"/> of wall time.</para>
/// </summary>
public sealed class TimeElapsed : StopCondition
{
    public TimeElapsed(double minutes)
    {
        if (!double.IsFinite(minutes) || minutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "The minutes must be a number above 0.");
        Minutes = minutes;
    }

    /// <summary>The minutes.</summary>
    public double Minutes { get; }

    public override string? Check(TrainingContext ctx) =>
        ctx.Elapsed.TotalMinutes >= Minutes ? string.Create(CultureInfo.InvariantCulture, $"ran for {Minutes:0.##} minutes") : null;
}
