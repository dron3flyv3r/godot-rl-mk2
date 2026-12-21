using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>A run's outcome.</summary>
public sealed record TrainResult(TrainedPolicy Policy, FinishReason Finish, long Steps,
                                 IReadOnlyList<(Metric Metric, float Value)> FinalMetrics);
