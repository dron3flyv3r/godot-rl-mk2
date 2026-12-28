using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>What one of the compared things has at every label of <see cref="BarGroups"/>.</summary>
public sealed record BarSeries(string Name, IReadOnlyList<float> Values);

/// <summary>For each label a bar of every series, in the series' colour, from zero. The names of the series are above.</summary>
public sealed record BarGroups(IReadOnlyList<string> Labels, IReadOnlyList<BarSeries> Series, MetricFormat Format = MetricFormat.Number) : Result;
