using System;
using System.Linq;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The critic's guesses say little about the rewards that come.</summary>
public sealed class ExplainedVarianceCheck : HealthCheck
{
    /// <summary>1 is a perfect guess and 0 is as good as always guessing the average. A tenth is hardly better than that.</summary>
    public const float Low = 0.1f;
    /// <summary>Every critic starts at 0, and needs some tens of updates on usual settings to get away from it.</summary>
    public const int EnoughSteps = 50_000;

    public override string Id => "explained_variance";
    public override string Label => "How well the critic guesses";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var explained = history.Of(Std.Metrics.ExplainedVariance);
        if (explained.Count == 0) return null;
        if (!history.IsLongEnough(explained, EnoughSteps)) return HealthReading.TooEarly(explained);
        // Exactly 0 is recorded when all returns are equal: there was nothing to guess.
        if (explained.Last(history.Window).Y.All(value => value == 0)) return null;
        return history.Now(explained) >= Low
            ? new HealthReading(HealthLevel.Good, "The critic's guesses of the coming reward are useful.", explained)
            : new HealthReading(HealthLevel.Warning, "The critic hardly guesses better than the average reward, so the agent learns slowly which actions were good.", explained)
            {
                Try = "Check that the observations show what the reward depends on. A larger network for the critic or more steps per update can help too.",
            };
    }
}
