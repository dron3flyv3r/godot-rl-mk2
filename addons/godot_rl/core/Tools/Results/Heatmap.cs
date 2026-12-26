using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

public enum ColorScale : byte { Sequential, Diverging }

/// <summary>Values row by row; NaN is an empty cell.</summary>
public sealed record Heatmap(IReadOnlyList<string> Rows, IReadOnlyList<string> Columns, IReadOnlyList<float> Values) : Result
{
    public ColorScale Scale { get; init; } = ColorScale.Sequential;

    /// <summary>Every item against every other; null is an empty cell.</summary>
    public static Heatmap Of<T>(IReadOnlyList<T> items, Func<T, string> label, Func<T, T, float?> value) => throw new NotImplementedException();
}
