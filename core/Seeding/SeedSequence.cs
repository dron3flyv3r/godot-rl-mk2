using System;
using System.Text;

namespace GodotRL.Seeding;

/// <summary>
/// Named seed hierarchy: <c>Root(seed).Spawn("behavior").Spawn("act")</c>. SplitMix64 over FNV-1a of the
/// label, identical in C# and <c>runtime/seed_sequence.gd</c>. Streams used by the core: <c>init</c>,
/// <c>act</c>, <c>update</c>, <c>env</c>, <c>curriculum</c>.
/// </summary>
public readonly struct SeedSequence
{
    readonly ulong _state;

    SeedSequence(ulong state) => _state = state;

    /// <summary>The state as a signed 64-bit integer (the GDScript twin's form).</summary>
    public long Seed => unchecked((long)_state);

    public static SeedSequence Root(long seed) => new(Mix(unchecked((ulong)seed)));
    public SeedSequence Spawn(string label) => new(Mix(_state ^ Fnv(label)));
    public SeedSequence Spawn(long index) => new(Mix(_state ^ Mix(unchecked((ulong)index) ^ 0xD1B54A32D192ED03UL)));
    public Rng Rng() => new(_state);

    public override string ToString() => Seed.ToString(System.Globalization.CultureInfo.InvariantCulture);

    static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    static ulong Fnv(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        ulong h = 0xCBF29CE484222325UL;
        Span<byte> bytes = label.Length <= 128 ? stackalloc byte[Encoding.UTF8.GetMaxByteCount(label.Length)] : new byte[Encoding.UTF8.GetMaxByteCount(label.Length)];
        int count = Encoding.UTF8.GetBytes(label, bytes);
        foreach (byte b in bytes[..count]) h = (h ^ b) * 0x100000001B3UL;
        return h;
    }
}
