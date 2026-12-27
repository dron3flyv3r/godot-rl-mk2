using System;

namespace GodotRL.Tools;

/// <summary>How many observations go through a network at once.</summary>
internal static class RowBatches
{
    const int MostValues = 1 << 21, Most = 256;

    public static int MostRows(int valuesPerRow) => Math.Clamp(MostValues / Math.Max(1, valuesPerRow), 1, Most);
}
