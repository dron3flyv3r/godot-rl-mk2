using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>The numbers with the first and the last colour of pictures that are looked at together.</summary>
static class PictureRange
{
    /// <summary>The lowest and the highest finite number of <paramref name="pictures"/>, around zero when one is <see cref="ColorScale.Diverging"/>; (0, 0) without any.</summary>
    public static (float Low, float High) Of(IEnumerable<Picture> pictures)
    {
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        bool isDiverging = false;
        foreach (var picture in pictures)
        {
            isDiverging |= picture.Scale == ColorScale.Diverging;
            foreach (float number in picture.Numbers)
            {
                if (!float.IsFinite(number)) continue;
                low = Math.Min(low, number);
                high = Math.Max(high, number);
            }
        }
        if (low > high) return (0, 0);
        float far = Math.Max(Math.Abs(low), Math.Abs(high));
        return isDiverging ? (-far, far) : (low, high);
    }
}
