using System;
using System.Linq;
using GodotRL.Algorithms.Sac;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The critic's error exploded: it still grows, or it stays far above what it was.</summary>
public sealed class ValueLossCheck : HealthCheck
{
    /// <summary>The loss is a squared error: a hundred times the loss is ten times the error.</summary>
    public const float Exploded = 100;
    /// <summary>Below this the critic is wrong by less than one point of reward, however much the loss grew.</summary>
    public const float SmallLoss = 1;
    /// <summary>When the critic explains half of the returns, the loss grew because the rewards did, and the critic follows.</summary>
    public const float FollowsTheReturns = 0.5f;
    /// <summary>Compared with a quarter of the run ago: the wobble of a loss that stays where it is, is smaller.</summary>
    public const float StillGrowing = 1.5f;
    /// <summary>
    /// Compared with a quarter of the run ago. A loss jumps when the agent first finds a reward, and then comes down as the critic learns it.
    /// </summary>
    public const float StillFalling = 0.9f;

    const string Advice = "Make the rewards smaller (about -1 to 1 for a step), or lower the learning rate.";

    public override string Id => "value_loss";
    public override string Label => "Value loss";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var loss = history.Of(history.Has(Std.Metrics.ValueLoss) ? Std.Metrics.ValueLoss : Sac.CriticLoss);
        if (loss.Count == 0) return null;
        if (!history.IsLongEnough(loss)) return HealthReading.TooEarly(loss);
        if (!IsFarAbove(history, loss)) return new HealthReading(HealthLevel.Good, "The critic's error stays within bounds.", loss);
        float change = history.Now(loss) / AQuarterAgo(history, loss);
        if (change < StillFalling) return new HealthReading(HealthLevel.Good, "The critic's error jumped, and is coming down again.", loss);
        return change > StillGrowing
            ? new HealthReading(HealthLevel.Problem, "The error of the critic, which guesses how much reward is still to come, keeps growing. The policy learns from those guesses.", loss) { Try = Advice }
            : new HealthReading(HealthLevel.Warning, "The error of the critic, which guesses how much reward is still to come, grew more than a hundred times and stays that high. The policy learns from those guesses.", loss) { Try = Advice };
    }

    static bool IsFarAbove(HealthHistory history, Series loss)
    {
        float now = history.Now(loss);
        var explained = history.Of(Std.Metrics.ExplainedVariance);
        bool follows = explained.Count > 0 && history.Now(explained) >= FollowsTheReturns;
        return now > SmallLoss && now > Exploded * history.Stretches(loss).Min() && !follows;
    }

    static float AQuarterAgo(HealthHistory history, Series loss) => history.Now(loss.First(loss.Count - Math.Max(history.Window, loss.Count / 4)));
}
