using System;
using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>How many values fall between each two neighbouring edges.</summary>
public sealed record Histogram(IReadOnlyList<float> Edges, IReadOnlyList<int> Counts) : Result
{
    public static Histogram Of(ReadOnlySpan<float> values, int bins = 40) => throw new NotImplementedException();
}
