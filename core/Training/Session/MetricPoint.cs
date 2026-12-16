using GodotRL.Keys;

namespace GodotRL.Training.Session;

/// <summary>One value of <c>metrics.bin</c>.</summary>
public readonly record struct MetricPoint(Metric Metric, long Step, double WallSeconds, float Value);
