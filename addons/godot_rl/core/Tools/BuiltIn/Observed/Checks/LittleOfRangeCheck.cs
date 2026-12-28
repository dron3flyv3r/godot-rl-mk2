using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A range is so wide that all values look almost the same to the network.</summary>
public sealed class LittleOfRangeCheck : ObservationCheck<ObservedNumber>
{
    /// <summary>All values then lie within a tenth of the -1 to 1 the network sees.</summary>
    public const float Little = 0.05f;

    public override string Id => "little_of_range";
    public override string Label => "Uses little of its range";

    public override ObservationLevel? Find(ObservedNumber observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.ShareOfRange < Little && !observed.NeverChanged ? ObservedWords.LevelByScale(observed.IsScaledByModel) : null;
    }

    public override string Describe(IReadOnlyList<ObservedNumber> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        string use = ObservedWords.For(found, "uses", "use"), their = ObservedWords.For(found, "its", "their");
        var range = found[0].Range!.Value;
        float lowest = found.Min(one => one.Lowest), highest = found.Max(one => one.Highest);
        bool areTogether = range.ShareOf(lowest, highest) < Little;
        string where = areTogether ? $"{their} values were between {NumberWords.Of(lowest)} and {NumberWords.Of(highest)}" : "each stays in another part of it";
        string what = areTogether ? "a range close to these values" : "observations of their own instead, each with a range close to its values";
        return $"{ObservedWords.Names(found)} {use} {NumberWords.PercentOf(found.Max(one => one.ShareOfRange!.Value))} of {their} range, {ObservedWords.Of(range)}: {where}. "
            + ObservedWords.AboutScale(found[0].IsScaledByModel, $"The network hardly sees them change. Give {(areTogether ? found[0].Observation : "them")} {what}.");
    }
}
