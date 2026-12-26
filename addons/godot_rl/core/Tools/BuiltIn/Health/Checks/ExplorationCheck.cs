using System;
using System.Linq;
using GodotRL.Algorithms.Sac;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The policy's randomness is almost gone, so it no longer finds anything new.</summary>
public sealed class ExplorationCheck : HealthCheck
{
    /// <summary>
    /// A twentieth of what the run started with. An agent that has learned its game explores less too, so the limit is far below the half
    /// or third where a normal run ends. For choices it is the share of the entropy, for continuous values the share of their spread.
    /// </summary>
    public const float LeftOver = 0.05f;

    public override string Id => "exploration";
    public override string Label => "Exploration";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var entropy = history.Of(Std.Metrics.Entropy);
        if (entropy.Count == 0) return null;
        if (!history.IsLongEnough(entropy)) return HealthReading.TooEarly(entropy);
        float start = history.AtStart(entropy), now = history.Now(entropy);
        bool? isGone = history.Run.ContinuousActions switch
        {
            // The entropy of a normal distribution falls by ln(k) when its spread becomes k times smaller, for each value.
            > 0 and int values => start - now > values * MathF.Log(1 / LeftOver),
            // Choices have an entropy of at least 0. A run that does not say what its actions are and goes below has continuous ones: then nothing is known.
            null when entropy.Y.Any(value => value < 0) => null,
            _ => start > 0 && now < LeftOver * start,
        };
        return isGone switch
        {
            null => null,
            false => new HealthReading(HealthLevel.Good, "The agent still tries different actions.", entropy),
            true => new HealthReading(HealthLevel.Warning, "The agent almost always does the same thing now. That is fine when it plays well; when it does not, it no longer finds anything better.", entropy)
            {
                Try = history.Run.Algorithm is SacConfig
                    ? "Set a higher Target Entropy, or lower the learning rate."
                    : "Raise the entropy coefficient (0.01 is a common start), or lower the learning rate.",
            },
        };
    }
}
