using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Tools;

public sealed record Bars(IReadOnlyList<string> Labels, IReadOnlyList<float> Values, MetricFormat Format = MetricFormat.Number) : Result;
