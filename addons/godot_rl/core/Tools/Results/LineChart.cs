using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools;

/// <summary>A line of points; <see cref="Y"/> has a value for each <see cref="X"/>.</summary>
public sealed record Series(string Name, IReadOnlyList<float> X, IReadOnlyList<float> Y)
{
    public int Count => Y.Count;

    /// <summary>The first <paramref name="count"/> points, or all when there are fewer.</summary>
    public Series First(int count) => Part(0, Math.Clamp(count, 0, Count));
    /// <summary>The newest <paramref name="count"/> points, or all when there are fewer.</summary>
    public Series Last(int count) => Part(Count - Math.Clamp(count, 0, Count), Count);

    Series Part(int from, int to) => new(Name, [.. X.Take(to).Skip(from)], [.. Y.Take(to).Skip(from)]);
}


public sealed record LineChart(params IReadOnlyList<Series> Series) : Result
{
    public string XLabel { get; init; } = "";
}
