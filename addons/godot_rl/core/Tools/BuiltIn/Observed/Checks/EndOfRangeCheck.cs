using System;
using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A value is cut off at its range: whatever is beyond looks the same to the agent.</summary>
public sealed class EndOfRangeCheck : ObservationCheck<ObservedNumber>
{
    /// <summary>One step in twenty. A value that only touches its end now and then loses little.</summary>
    public const float Often = 0.05f;

    static readonly GameRange Share = new(0f, 1f);

    public override string Id => "end_of_range";
    public override string Label => "At the end of its range";

    /// <summary>
    /// Not for a value that has nothing beyond its ends: a flag or a choice, which takes few values, and a share from 0 to 1, such as the distance of a ray, which is 1 when it
    /// hits nothing. An older recording does not know the ranges, so it cannot tell which those are.
    /// </summary>
    public override ObservationLevel? Find(ObservedNumber observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.ShareAtEnds >= Often && !observed.HasFewValues && observed.Range is { } range && range != Share ? ObservationLevel.Warning : null;
    }

    public override string Describe(IReadOnlyList<ObservedNumber> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        string ends = ObservedWords.For(found, "was at the end of its range", "were at the end of their range");
        return $"{ObservedWords.Names(found)} {ends} in {ObservedWords.Percents(found, one => one.ShareAtEnds)} of the steps. "
            + $"The agent cannot tell values beyond it apart. If the game goes there, give {found[0].Observation} a wider range than {ObservedWords.Of(found[0].Range!.Value)}.";
    }
}
