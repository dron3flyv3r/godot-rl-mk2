using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A number became NaN or infinite. Training ends the run then, before it records the number, so the end of the run counts too.</summary>
public sealed class FiniteNumbersCheck : HealthCheck
{
    public override string Id => "finite_numbers";
    public override string Label => "Broken numbers";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var run = history.Run;
        if (run.Finish is { Kind: FinishKind.Diverged } finish)
            return Broken($"The run ended because a number was no longer a number ({finish.Detail}).", history);
        string[] broken = [.. run.Metrics.Select(metric => BrokenIn(run.Of(metric))).OfType<string>()];
        if (broken.Length > 0) return Broken($"Not a number any more: {string.Join(", ", broken)}.", history);
        return run.Metrics.Count == 0 ? null : new HealthReading(HealthLevel.Good, "Every recorded value is a normal number.");
    }

    static HealthReading Broken(string meaning, HealthHistory history) =>
        new(HealthLevel.Problem, meaning, [.. Behind(history)])
        {
            Try = "Lower the learning rate, and check that no observation or reward can be huge or NaN. Go on from an earlier checkpoint.",
        };

    static IEnumerable<Series> Behind(HealthHistory history) =>
        new[] { Std.Metrics.GradNorm }.Where(history.Has).Select(history.Of).Where(series => series.Count > 0);

    static string? BrokenIn(Series series)
    {
        for (int i = 0; i < series.Count; i++)
            if (!float.IsFinite(series.Y[i])) return string.Create(CultureInfo.InvariantCulture, $"{series.Name} at step {series.X[i]:#,0}");
        return null;
    }
}
