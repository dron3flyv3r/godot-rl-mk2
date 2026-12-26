using System;
using System.Linq;
using GodotRL.Algorithms.Sac;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The critic's error grows without end.</summary>
public sealed class ValueLossCheck : HealthCheck
{
    /// <summary>The loss is a squared error: a hundred times the loss is ten times the error.</summary>
    public const float Exploded = 100;
    /// <summary>Below this the critic is wrong by less than one point of reward, however much the loss grew.</summary>
    public const float SmallLoss = 1;
    /// <summary>When the critic explains half of the returns, the loss grew because the rewards did, and the critic follows.</summary>
    public const float FollowsTheReturns = 0.5f;

    public override string Id => "value_loss";
    public override string Label => "Value loss";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var loss = history.Of(history.Has(Std.Metrics.ValueLoss) ? Std.Metrics.ValueLoss : Sac.CriticLoss);
        if (loss.Count == 0) return null;
        if (!history.IsLongEnough(loss)) return HealthReading.TooEarly(loss);
        return IsExploding(history, loss)
            ? new HealthReading(HealthLevel.Problem, "The error of the critic, which guesses how much reward is still to come, keeps growing. The policy learns from those guesses.", loss)
            {
                Try = "Make the rewards smaller (about -1 to 1 for a step), or lower the learning rate.",
            }
            : new HealthReading(HealthLevel.Good, "The critic's error stays within bounds.", loss);
    }

    static bool IsExploding(HealthHistory history, Series loss)
    {
        float now = history.Now(loss);
        float before = history.Now(loss.First(loss.Count - history.Window));
        float lowest = history.Stretches(loss).Min();
        var explained = history.Of(Std.Metrics.ExplainedVariance);
        bool follows = explained.Count > 0 && history.Now(explained) >= FollowsTheReturns;
        return now > SmallLoss && now > Exploded * lowest && now > before && !follows;
    }
}
