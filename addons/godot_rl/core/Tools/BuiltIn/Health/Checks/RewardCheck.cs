using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Keys;
using GodotRL.SelfPlay;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The episode reward never got better than at the start.</summary>
public sealed class RewardCheck : HealthCheck
{
    /// <summary>
    /// How many times the start's own uncertainty (its standard error) counts as better. Over a long run the best of many windows is two
    /// or three above by luck alone.
    /// </summary>
    public const float MoreThanLuck = 4;
    /// <summary>Easy games move within some tens of thousands of steps; most need more, so nothing is said earlier.</summary>
    public const int EnoughSteps = 200_000;

    public override string Id => "reward";
    public override string Label => "Reward";

    /// <summary>
    /// Nothing for self-play, where a better opponent takes the reward away again. Lessons count as progress: each new one is harder.
    /// </summary>
    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var reward = history.Of(Std.Metrics.EpisodeReward);
        if (reward.Count == 0 || history.Has(SelfPlayMetrics.Rating)) return null;
        if (HasNewLesson(history)) return new HealthReading(HealthLevel.Good, "The agent reached a new lesson.", reward);
        if (HasImproved(history, reward)) return new HealthReading(HealthLevel.Good, "The reward got better than it was at the start.", reward);
        if (!history.IsLongEnough(reward, EnoughSteps)) return HealthReading.TooEarly(reward);
        return new HealthReading(HealthLevel.Warning, "The reward is no better than at the start. That is fine for an agent that could already play when the run began.", reward)
        {
            Try = "Check that random play sometimes earns a reward, and give small rewards on the way to the goal. Run Check scene in the Train menu.",
        };
    }

    static bool HasNewLesson(HealthHistory history)
    {
        var lesson = history.Of(Std.Metrics.Lesson);
        return lesson.Count > 0 && lesson.Y.Max() > lesson.Y[0];
    }

    static bool HasImproved(HealthHistory history, Series reward)
    {
        if (!history.IsLongEnough(reward)) return false;
        var start = reward.First(history.Window).Y;
        double mean = start.Average(value => (double)value);
        double error = Math.Sqrt(start.Average(value => (value - mean) * (value - mean)) / start.Count);
        return Windows(reward.Y, history.Window).Max() - mean > MoreThanLuck * error;
    }

    static IEnumerable<double> Windows(IReadOnlyList<float> values, int size) =>
        values.Chunk(size).Where(chunk => chunk.Length == size).Select(chunk => chunk.Average(value => (double)value));
}
