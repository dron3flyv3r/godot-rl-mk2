namespace GodotRL.Training;

/// <summary>One update's result: counts and its metric frame (reused; valid during the call).</summary>
public readonly record struct UpdateInfo(int Update, long TotalSteps, int StepsUsed, MetricFrame Metrics);
