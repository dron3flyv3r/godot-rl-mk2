using System.Collections.Generic;

namespace GodotRL.Tools;

public sealed record Series(string Name, IReadOnlyList<float> X, IReadOnlyList<float> Y);

public sealed record LineChart(params IReadOnlyList<Series> Series) : Result
{
    public string XLabel { get; init; } = "";
}
