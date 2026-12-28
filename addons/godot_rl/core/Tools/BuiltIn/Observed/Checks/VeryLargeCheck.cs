using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A value without a range is far larger than the others.</summary>
public sealed class VeryLargeCheck : ObservationCheck<ObservedNumber>
{
    /// <summary>A value with a range is at most 1. One of ten times that decides alone what the first layer gives.</summary>
    public const float Large = 10f;

    public override string Id => "very_large";
    public override string Label => "Very large";

    public override ObservationLevel? Find(ObservedNumber observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.Range is null && LargestOf(observed) > Large && !observed.NeverChanged ? ObservedWords.LevelByScale(observed.IsScaledByModel) : null;
    }

    public override string Describe(IReadOnlyList<ObservedNumber> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        var largest = found.MaxBy(LargestOf)!;
        float value = MathF.Abs(largest.Lowest) > MathF.Abs(largest.Highest) ? largest.Lowest : largest.Highest;
        return $"{ObservedWords.Names(found)} {ObservedWords.For(found, "has", "have")} no range and went as far as {NumberWords.Of(value)}. "
            + ObservedWords.AboutScale(found[0].IsScaledByModel, $"Large values drown the small ones. Give {found[0].Observation} a range.");
    }

    static float LargestOf(ObservedNumber observed) => MathF.Max(MathF.Abs(observed.Lowest), MathF.Abs(observed.Highest));
}
