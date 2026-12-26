using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

[GdMirror(HeatmapResultKind.Script, Member = "RLColorScale")]
public enum ColorScale : byte { Sequential, Diverging }

/// <summary>Values row by row; NaN is an empty cell.</summary>
public sealed record Heatmap(IReadOnlyList<string> Rows, IReadOnlyList<string> Columns, IReadOnlyList<float> Values) : Result
{
    public ColorScale Scale { get; init; } = ColorScale.Sequential;

    /// <summary>Every item against every other; null is an empty cell.</summary>
    public static Heatmap Of<T>(IReadOnlyList<T> items, Func<T, string> label, Func<T, T, float?> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        string[] names = [.. items.Select(label)];
        float[] values = [.. items.SelectMany(_ => items, (row, column) => value(row, column) ?? float.NaN)];
        return new Heatmap(names, names, values);
    }
}
