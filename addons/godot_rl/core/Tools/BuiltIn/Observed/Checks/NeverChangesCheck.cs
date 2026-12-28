using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A value was the same in every step, so it told the agent nothing.</summary>
public sealed class NeverChangesCheck : ObservationCheck<ObservedNumber>
{
    public override string Id => "never_changes";
    public override string Label => "Never changes";

    public override ObservationLevel? Find(ObservedNumber observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.NeverChanged && observed.NotFinite == 0 && observed.Steps > 1 ? ObservationLevel.Warning : null;
    }

    public override string Describe(IReadOnlyList<ObservedNumber> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        float value = found[0].Lowest;
        string was = found.All(one => one.Lowest == value) ? $"{ObservedWords.For(found, "was", "were")} {NumberWords.Of(value)} in every step."
            : "did not change in any step.";
        string them = ObservedWords.For(found, "it", "them");
        string todo = $"heck that the game writes the value it should, or leave {them} out.";
        return $"{ObservedWords.Names(found)} {was} " + (found.All(MayBeFlag) ? $"For a flag or a choice, it may just not have happened in this recording. Else c{todo}" : $"C{todo}");
    }

    /// <summary>A flag has no range and is 0 or 1; a recording that knows no ranges cannot tell.</summary>
    static bool MayBeFlag(ObservedNumber observed) => observed.Range is null && (observed.Lowest is 0 or 1);
}
