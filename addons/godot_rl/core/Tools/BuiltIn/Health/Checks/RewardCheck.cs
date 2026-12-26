using System;
using System.Globalization;
using System.Linq;
using GodotRL.Keys;
using GodotRL.SelfPlay;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The episode reward never got better than at the start, or got better and fell back.</summary>
public sealed class RewardCheck : HealthCheck
{
    /// <summary>
    /// How many times the start's own uncertainty (its standard error) counts as better. Over a long run the best of many windows is two
    /// or three above by luck alone.
    /// </summary>
    public const float MoreThanLuck = 4;
    /// <summary>A reward goes up and down on its way; losing more than half of all that was gained is a fall.</summary>
    public const float Kept = 0.5f;
    /// <summary>Easy games move within some tens of thousands of steps; most need more, so nothing is said earlier.</summary>
    public const int EnoughSteps = 200_000;

    const string GoBack = "Go on from the best model of this run, with a lower learning rate.";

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
        var way = history.IsLongEnough(reward) ? RewardWay.Of(reward, history.Window) : null;
        if (way is not null && way.HasFallen(MoreThanLuck, Kept))
            return new HealthReading(HealthLevel.Warning, string.Create(CultureInfo.InvariantCulture, $"The reward was best around step {way.BestStep:#,0}, and most of what the agent had gained by then is gone."), reward)
            {
                Try = GoBack,
            };
        if (way is not null && way.HasImproved(MoreThanLuck)) return new HealthReading(HealthLevel.Good, "The reward got better than it was at the start.", reward);
        if (!history.IsLongEnough(reward, EnoughSteps)) return HealthReading.TooEarly(reward);
        if (way!.IsWorseThanAtStart(MoreThanLuck)) return new HealthReading(HealthLevel.Warning, "The reward is lower than at the start: the agent got worse.", reward) { Try = GoBack };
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
}
