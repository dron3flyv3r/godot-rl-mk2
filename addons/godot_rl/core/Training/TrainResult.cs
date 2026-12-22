using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>How a run turned out.</summary>
/// <param name="Policy">The trained policy.</param>
/// <param name="Finish">Why the run ended and who ended it.</param>
/// <param name="Steps">Steps taken.</param>
/// <param name="FinalMetrics">The numbers of the last update.</param>
public sealed record TrainResult(TrainedPolicy Policy, FinishReason Finish, long Steps,
                                 IReadOnlyList<(Metric Metric, float Value)> FinalMetrics);
