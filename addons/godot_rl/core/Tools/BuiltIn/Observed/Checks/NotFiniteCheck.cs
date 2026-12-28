using System;
using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A value was NaN or infinite, which makes everything the network computes from it useless.</summary>
public sealed class NotFiniteCheck : ObservationCheck<ObservedNumber>
{
    public override string Id => "not_finite";
    public override string Label => "Not a number";

    public override ObservationLevel? Find(ObservedNumber observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.NotFinite > 0 ? ObservationLevel.Warning : null;
    }

    public override string Describe(IReadOnlyList<ObservedNumber> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        return $"{ObservedWords.Names(found)} {ObservedWords.For(found, "was", "were")} not a number (NaN or infinite) in {ObservedWords.Percents(found, one => (float)one.NotFinite / one.Steps)} of the steps. "
            + "The network cannot act on that or learn from it. Look for a division by zero where the game works it out.";
    }
}
