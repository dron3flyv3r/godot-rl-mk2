using System;

namespace GodotRL.Algorithms;

/// <summary>
/// How target critics follow their online critics, one <see cref="CriticSet.UpdateTargets"/> call at a time:
/// <c>target ← (1 − w) · target + w · online</c> with <c>w = Weight(call)</c> (1 copies, 0 leaves them).
/// </summary>
public abstract record TargetUpdate
{
    /// <summary>The weight of the online critics at the <paramref name="call"/>-th update (counted from 1).</summary>
    public abstract float Weight(long call);

    /// <summary>Polyak averaging: every call moves the targets <see cref="Tau"/> of the way (SAC's 0.005).</summary>
    public sealed record Polyak : TargetUpdate
    {
        public Polyak(float tau)
        {
            if (!(tau > 0f && tau <= 1f)) throw new ArgumentOutOfRangeException(nameof(tau), tau, "Tau lies in (0, 1].");
            Tau = tau;
        }

        public float Tau { get; }
        public override float Weight(long call) => Tau;
    }

    /// <summary>A hard copy on every <see cref="Steps"/>-th call (DQN's target network).</summary>
    public sealed record HardEvery : TargetUpdate
    {
        public HardEvery(int steps)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
            Steps = steps;
        }

        public int Steps { get; }
        public override float Weight(long call) => call % Steps == 0 ? 1f : 0f;
    }
}
