using System;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>One of <see cref="Options"/>, picked by <see cref="Weights"/> (not normalised; empty = equal).</summary>
public sealed class ChoiceParam : ParamDistribution
{
    internal const string OptionsKey = "options", WeightsKey = "weights";
    readonly float[] _options;
    readonly double[] _weights;
    readonly double _total;

    /// <param name="options">The options' flat values one after another (<paramref name="size"/> each).</param>
    public ChoiceParam(float[] options, int size, double[]? weights = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        if (options.Length == 0 || options.Length % size != 0)
            throw new ArgumentException($"A choice needs at least one option of {size} values; it has {options.Length} values.", nameof(options));
        int count = options.Length / size;
        if (weights is { Length: > 0 } && weights.Length != count)
            throw new ArgumentException($"A choice has {count} options but {weights.Length} weights.", nameof(weights));
        _options = (float[])options.Clone();
        _weights = weights is { Length: > 0 } ? (double[])weights.Clone() : Equal(count);
        foreach (double weight in _weights)
        {
            if (!double.IsFinite(weight) || weight < 0) throw new ArgumentException($"A choice's weight {weight} must be a finite number ≥ 0.", nameof(weights));
            _total += weight;
        }
        if (!(_total > 0)) throw new ArgumentException("A choice's weights must not all be 0.", nameof(weights));
        Size = size;
    }

    public int Size { get; }
    public int Count => _weights.Length;
    public ReadOnlySpan<float> Option(int index) => _options.AsSpan(index * Size, Size);
    public ReadOnlySpan<double> Weights => _weights;
    public override ParamDistributionKind Kind => ParamDistributionKinds.Choice;

    public override void Draw(Rng rng, Span<float> into)
    {
        int picked = Count - 1;
        if (Count > 1)
        {
            double r = rng.NextDouble() * _total;
            for (int i = 0; i < Count; i++)
            {
                if (_weights[i] <= 0) continue;
                picked = i;
                r -= _weights[i];
                if (r < 0) break;
            }
        }
        Option(picked).CopyTo(into);
    }

    public override string Describe()
    {
        var parts = new string[Count];
        for (int i = 0; i < Count; i++) parts[i] = ParamSlots.Text(Option(i));
        return "one of " + string.Join(", ", parts);
    }

    public override void Write(StateWriter w)
    {
        w.Floats(OptionsKey, _options);
        w.Doubles(WeightsKey, _weights);
    }

    static double[] Equal(int count)
    {
        var weights = new double[count];
        Array.Fill(weights, 1.0);
        return weights;
    }
}
