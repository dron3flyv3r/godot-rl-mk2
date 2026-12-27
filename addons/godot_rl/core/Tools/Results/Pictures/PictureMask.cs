using System;

namespace GodotRL.Tools;

/// <summary>Turns how much each pixel matters into shares from 0 to 1.</summary>
static class PictureMask
{
    /// <summary>This share of the pixels, the highest, is full. One stray pixel then does not leave the rest in the dark.</summary>
    const double FullShare = 0.02;

    public static float[] Shares(ReadOnlySpan<float> mask, float? fullAt)
    {
        float full = FullAt(mask, fullAt);
        var shares = new float[mask.Length];
        for (int i = 0; i < shares.Length; i++) shares[i] = mask[i] > 0 ? Math.Min(mask[i] / full, 1) : 0;
        return shares;
    }

    /// <summary>The number that is full; 1 when none is above zero.</summary>
    public static float FullAt(ReadOnlySpan<float> mask, float? asked)
    {
        if (asked is { } given)
            return given > 0 && float.IsFinite(given) ? given : throw new ArgumentOutOfRangeException(nameof(asked), given, "The number that is fully lit must be above zero.");
        float[] sorted = mask.ToArray();
        for (int i = 0; i < sorted.Length; i++)
            if (!float.IsFinite(sorted[i])) sorted[i] = 0;
        Array.Sort(sorted);
        float full = sorted[^(1 + (int)(sorted.Length * FullShare))];
        return full > 0 ? full : sorted[^1] > 0 ? sorted[^1] : 1;
    }
}
