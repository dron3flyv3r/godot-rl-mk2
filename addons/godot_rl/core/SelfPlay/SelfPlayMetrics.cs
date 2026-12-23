using GodotRL.Keys;

namespace GodotRL.SelfPlay;

/// <summary>What a self-play run charts.</summary>
public static class SelfPlayMetrics
{
    /// <summary>How strong the newest policy is against the opponents it met.</summary>
    public static readonly Metric Rating = new("self_play/rating", MetricGroup.Evaluation, reduce: Reduce.Last);
}
