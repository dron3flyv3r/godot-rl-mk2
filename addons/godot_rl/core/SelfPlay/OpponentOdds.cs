using System;
using System.Collections.Generic;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;
using GodotRL.Seeding;

namespace GodotRL.SelfPlay;

/// <summary>One possible opponent and its weight against the others.</summary>
public readonly record struct OpponentOdd(Cast Cast, float Weight);

/// <summary>How likely each opponent of a line-up is: decided where training happens, drawn from where the matches are played.</summary>
public sealed class OpponentOdds
{
    /// <summary>Only the newest policy.</summary>
    public static readonly OpponentOdds LatestOnly = new(1f, []);

    readonly OpponentOdd[] _others;
    readonly float _total;

    public OpponentOdds(float latestRatio, IReadOnlyList<OpponentOdd> others)
    {
        ArgumentNullException.ThrowIfNull(others);
        LatestRatio = latestRatio;
        _others = [.. others];
        foreach (var other in _others) _total += other.Weight;
    }

    /// <summary>The chance to meet the newest policy.</summary>
    public float LatestRatio { get; }
    public IReadOnlyList<OpponentOdd> Others => _others;

    /// <summary>One opponent; the newest policy when there is no other. Always takes two numbers, so a stream stays in step whatever is drawn.</summary>
    public Cast Draw(Rng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        bool latest = rng.NextFloat() < LatestRatio;
        float at = rng.NextFloat() * _total;
        if (latest || !(_total > 0f)) return Cast.Live;
        var last = Cast.Live;
        foreach (var other in _others)
        {
            if (!(other.Weight > 0f)) continue;
            last = other.Cast;
            at -= other.Weight;
            if (at < 0f) break;
        }
        return last;
    }

    public static ISyncCodec<OpponentOdds> Codec { get; } = new WireCodec();

    sealed class WireCodec : ISyncCodec<OpponentOdds>
    {
        public void Write(WireBuffer buffer, OpponentOdds value)
        {
            buffer.WriteF32(value.LatestRatio);
            buffer.WriteU16(checked((ushort)value._others.Length));
            foreach (var (cast, weight) in value._others)
            {
                cast.Write(buffer);
                buffer.WriteF32(weight);
            }
        }

        public OpponentOdds Read(ref WireReader reader)
        {
            float latest = reader.ReadF32();
            var others = new OpponentOdd[reader.ReadU16()];
            for (int i = 0; i < others.Length; i++) others[i] = new OpponentOdd(Cast.Read(ref reader), reader.ReadF32());
            return new OpponentOdds(latest, others);
        }
    }
}
