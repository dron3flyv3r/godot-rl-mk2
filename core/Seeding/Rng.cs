using System;
using GodotRL.State;

namespace GodotRL.Seeding;

/// <summary>
/// xoshiro256** seeded by SplitMix64, written here so sequences never change across .NET versions.
/// Not thread-safe; each stream has its own instance.
/// </summary>
public sealed class Rng : IStateful
{
    public Rng(ulong seed) => throw new NotImplementedException();

    public ulong NextULong() => throw new NotImplementedException();
    /// <summary>Uniform in [0, 1).</summary>
    public float NextFloat() => throw new NotImplementedException();
    public double NextDouble() => throw new NotImplementedException();
    /// <summary>Uniform in [0, <paramref name="count"/>), rejection-sampled (no modulo bias).</summary>
    public int NextInt(int count) => throw new NotImplementedException();
    /// <summary>Standard normal (Box-Muller, the spare value cached).</summary>
    public float NextGaussian() => throw new NotImplementedException();
    public void Shuffle(Span<int> values) => throw new NotImplementedException();

    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();
}
