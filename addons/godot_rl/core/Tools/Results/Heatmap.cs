using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Discovery;

namespace GodotRL.Tools;

[GdMirror(HeatmapResultKind.Script, Member = "RLColorScale")]
public enum ColorScale : byte { Sequential, Diverging }

/// <summary>Values row by row; NaN is an empty cell.</summary>
public sealed record Heatmap(IReadOnlyList<string> Rows, IReadOnlyList<string> Columns, IReadOnlyList<float> Values) : Result, IPickable
{
    public ColorScale Scale { get; init; } = ColorScale.Sequential;
    /// <summary>What a low and a high value mean, beside the colours below the cells; null for the numbers themselves.</summary>
    public SideTitles? Sides { get; init; }
    /// <summary>What one column is, such as "step": columns without labels are then counted from 1.</summary>
    public string ColumnName { get; init; } = "";
    /// <summary>Labels under runs of columns.</summary>
    public IReadOnlyList<HeatmapBand> Bands { get; init; } = [];
    /// <summary>What the bands are, such as "action".</summary>
    public string BandsTitle { get; init; } = "";

    ItemPick? Pick { get; init; }

    public string? PickedOption => Pick?.Option;
    public int PickCount => Columns.Count > 0 ? Columns.Count : (Values.Count + Math.Max(Rows.Count, 1) - 1) / Math.Max(Rows.Count, 1);
    public object? PickedValue(int item) => Pick?.ValueOf(item);
    public object? ChosenValue => Pick?.Chosen;

    /// <summary>
    /// A click on a column, or the slider under it, sets <paramref name="option"/> (<c>() =&gt; Step</c>), and the tool runs again.
    /// <paramref name="value"/> gets the column's place, from 0.
    /// </summary>
    public Heatmap PicksColumn<TValue>(Expression<Func<TValue>> option, Func<int, TValue> value) => this with { Pick = ItemPick.Of(option, value) };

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
