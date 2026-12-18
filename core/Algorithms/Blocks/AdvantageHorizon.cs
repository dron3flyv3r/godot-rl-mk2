using System;

namespace GodotRL.Algorithms;

/// <summary>
/// How far a GAE advantage looks ahead: about <c>1 / (1 − γλ)</c> steps. <see cref="Floor"/> is the per-agent step floor of
/// a GAE algorithm (PPO's <see cref="Data.IStepFloor"/>): <see cref="LookAheads"/> look-aheads, so each agent's piece of a
/// rollout is long enough that its advantages come mostly from rewards, not from the critic's guess at the cut.
/// </summary>
public static class AdvantageHorizon
{
    public const int LookAheads = 3;
    public const int MinFloor = 8;
    public const int MaxFloor = 256;

    /// <summary>The steps one advantage looks ahead, <c>1 / (1 − γλ)</c>; infinite when γλ is 1 or not a number.</summary>
    public static double Of(float gamma, float lambda)
    {
        double rest = 1.0 - (double)gamma * lambda;
        return rest > 0 ? 1.0 / rest : double.PositiveInfinity;
    }

    /// <summary><c>ceil(3 / (1 − γλ))</c>, clamped to 8..256: 51 at γ 0.99 and λ 0.95.</summary>
    public static int Floor(float gamma, float lambda) =>
        (int)Math.Clamp(Math.Ceiling(LookAheads * Of(gamma, lambda)), MinFloor, MaxFloor);
}
