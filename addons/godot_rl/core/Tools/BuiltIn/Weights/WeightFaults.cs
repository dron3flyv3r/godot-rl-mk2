using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What looks wrong about the weights, in plain sentences; one that says so when nothing does.</summary>
static class WeightFaults
{
    /// <summary>
    /// Layers start with weights around 1 or smaller, and training moves them slowly. Far above that a tanh unit is always at its end, and
    /// a small change of an observation makes a large change of the action.
    /// </summary>
    public const float VeryLarge = 10;

    public static IReadOnlyList<Text> In(IReadOnlyList<ParameterStats> all)
    {
        Text[] found = [.. all.SelectMany(NotFinite), .. all.SelectMany(TooLarge), .. all.SelectMany(Dead)];
        return found.Length > 0 ? found : [new Text("Nothing looks wrong with the weights.", TextTone.Good)];
    }

    static IEnumerable<Text> NotFinite(ParameterStats stats)
    {
        if (stats.NotFinite > 0)
            yield return new Text($"{stats.Parameter.Title}: {Count(stats.NotFinite, "value is", "values are")} not a number. The model cannot be used; "
                + "go back to an earlier one and train with a lower learning rate.", TextTone.Problem);
    }

    static IEnumerable<Text> TooLarge(ParameterStats stats)
    {
        if (stats.Largest > VeryLarge)
            yield return new Text(string.Create(CultureInfo.InvariantCulture, $"{stats.Parameter.Title}: the largest value is {stats.Largest:0.#}, which is a lot. ")
                + "Actions may jump at small changes. A lower learning rate or smaller rewards keep weights smaller.", TextTone.Warning);
    }

    static IEnumerable<Text> Dead(ParameterStats stats)
    {
        if (stats.DeadUnits > 0)
            yield return new Text($"{stats.Parameter.Title}: {stats.DeadUnits} of {Count(stats.Parameter.Units, "unit ignores", "units ignore")} all inputs, because every weight is near zero. "
                + "A few do no harm; with many, the layer could be smaller.", TextTone.Warning);
    }

    static string Count(int count, string one, string several) => $"{count} {(count == 1 ? one : several)}";
}
