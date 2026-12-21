using System;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// Uniform between <see cref="Min"/> and <see cref="Max"/>, each component on its own: [min, max) for a float, both
/// ends included when <see cref="Whole"/> (a discrete field's choice indices, an integer).
/// </summary>
public sealed class RangeParam : ParamDistribution
{
    internal const string MinKey = "min", MaxKey = "max";
    readonly float[] _min, _max;

    public RangeParam(float[] min, float[] max, bool whole = false)
    {
        ArgumentNullException.ThrowIfNull(min);
        ArgumentNullException.ThrowIfNull(max);
        if (min.Length != max.Length) throw new ArgumentException($"A range's min has {min.Length} values and its max {max.Length}.", nameof(max));
        _min = (float[])min.Clone();
        _max = (float[])max.Clone();
        Whole = whole;
    }

    public ReadOnlySpan<float> Min => _min;
    public ReadOnlySpan<float> Max => _max;
    public bool Whole { get; }
    public override ParamDistributionKind Kind => ParamDistributionKinds.Range;

    public override void Draw(Rng rng, Span<float> into)
    {
        for (int i = 0; i < _min.Length; i++)
        {
            float low = _min[i], high = _max[i];
            if (!Whole) into[i] = low + (float)(rng.NextDouble() * (high - low));
            else
            {
                double span = Math.Floor(high) - Math.Ceiling(low) + 1;
                into[i] = (float)(Math.Ceiling(low) + (span <= int.MaxValue ? rng.NextInt((int)span) : Math.Floor(rng.NextDouble() * span)));
            }
        }
    }

    public override string Describe() => $"{ParamSlots.Text(_min)} … {ParamSlots.Text(_max)}";

    public override void Write(StateWriter w)
    {
        w.Floats(MinKey, _min);
        w.Floats(MaxKey, _max);
    }
}
