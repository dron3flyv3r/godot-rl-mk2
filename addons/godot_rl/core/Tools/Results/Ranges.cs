using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Tools;

/// <summary>A measured value, and from where to where the true one most likely is.</summary>
public sealed record MeasuredValue(string Label, float Value, float Low, float High);

/// <summary>A dot with a line through it for each measured value, all on one axis: how sure each is, and how far apart they are.</summary>
public sealed record Ranges(IReadOnlyList<MeasuredValue> Rows, MetricFormat Format = MetricFormat.Number) : Result;
