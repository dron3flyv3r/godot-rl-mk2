using System;

namespace GodotRL.Seeding;

/// <summary>
/// Named seed hierarchy: <c>Root(seed).Spawn("behavior").Spawn("act")</c>. SplitMix64 over FNV-1a of the
/// label, identical in C# and <c>runtime/seed_sequence.gd</c>. Streams used by the core: <c>init</c>,
/// <c>act</c>, <c>update</c>, <c>env</c>, <c>curriculum</c>.
/// </summary>
public readonly struct SeedSequence
{
    SeedSequence(long seed) => Seed = seed;

    public long Seed { get; }

    public static SeedSequence Root(long seed) => new(seed);
    public SeedSequence Spawn(string label) => throw new NotImplementedException();
    public SeedSequence Spawn(long index) => throw new NotImplementedException();
    public Rng Rng() => throw new NotImplementedException();
}
