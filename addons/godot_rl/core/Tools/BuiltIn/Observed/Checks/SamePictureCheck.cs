using System;
using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A camera or a grid showed the same in every step.</summary>
public sealed class SamePictureCheck : ObservationCheck<ObservedPicture>
{
    public override string Id => "same_picture";
    public override string Label => "Same picture";

    public override ObservationLevel? Find(ObservedPicture observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        return observed.NeverChanged && observed.Steps > 1 ? ObservationLevel.Warning : null;
    }

    public override string Describe(IReadOnlyList<ObservedPicture> found) =>
        $"{ObservedWords.Names(found)} was the same picture in every step. Check that the sensor looks at the game, and that nothing hides what it should see.";
}
