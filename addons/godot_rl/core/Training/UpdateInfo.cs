namespace GodotRL.Training;

/// <summary>What one update did.</summary>
/// <param name="Update">The update's number, from 1.</param>
/// <param name="TotalSteps">Steps taken so far.</param>
/// <param name="StepsUsed">Steps this update learned from.</param>
/// <param name="Metrics">The update's numbers; valid during the call only.</param>
public readonly record struct UpdateInfo(int Update, long TotalSteps, int StepsUsed, MetricFrame Metrics);
