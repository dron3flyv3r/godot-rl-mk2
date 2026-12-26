using System;
using GodotRL.Algorithms;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Each update changes the policy so much that it can lose what it learned.</summary>
public sealed class PolicyStepCheck : HealthCheck
{
    /// <summary>For a run without a target of its own: PPO that works stays below this ("The 37 implementation details of PPO", ICLR blog 2022).</summary>
    public const float UsualTarget = 0.02f;
    /// <summary>With a target the epochs already stop at 1.5 times it, so three times is no normal overshoot.</summary>
    public const float FarAbove = 3;

    public override string Id => "policy_step";
    public override string Label => "Size of the policy's steps";

    public override HealthReading? Read(HealthHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var kl = history.Of(Std.Metrics.ApproxKl);
        if (kl.Count == 0) return null;
        float? own = history.Run.Algorithm is ClippedPolicyConfig { TargetKl: > 0 and var set } ? set : null;
        float target = own ?? UsualTarget;
        var line = new Series(own is null ? "Usual limit" : "Target KL", [kl.X[0], kl.X[^1]], [target, target]);
        if (!history.IsLongEnough(kl)) return HealthReading.TooEarly(kl, line);
        return history.Now(kl) <= FarAbove * target
            ? new HealthReading(HealthLevel.Good, "Each update changes the policy by a normal amount.", kl, line)
            : new HealthReading(HealthLevel.Warning, "Each update changes the policy a lot (a high KL). The reward may suddenly drop.", kl, line)
            {
                Try = own is null ? "Lower the learning rate or the epochs, or set a target KL of 0.02." : "Lower the learning rate or the epochs.",
            };
    }
}
