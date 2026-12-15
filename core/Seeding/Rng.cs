using System;
using GodotRL.State;

namespace GodotRL.Seeding;

/// <summary>
/// xoshiro256** seeded by SplitMix64, written here so sequences never change across .NET versions.
/// Not thread-safe; each stream has its own instance.
/// </summary>
public sealed class Rng : IStateful
{
    ulong _s0, _s1, _s2, _s3;
    float _spareGaussian;
    bool _hasSpare;

    public Rng(ulong seed)
    {
        ulong z = seed;
        _s0 = SplitMix64(ref z);
        _s1 = SplitMix64(ref z);
        _s2 = SplitMix64(ref z);
        _s3 = SplitMix64(ref z);
    }

    static ulong SplitMix64(ref ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        ulong r = z;
        r = (r ^ (r >> 30)) * 0xBF58476D1CE4E5B9UL;
        r = (r ^ (r >> 27)) * 0x94D049BB133111EBUL;
        return r ^ (r >> 31);
    }

    static ulong Rotl(ulong x, int k) => (x << k) | (x >> (64 - k));

    public ulong NextULong()
    {
        ulong result = Rotl(_s1 * 5, 7) * 9;
        ulong t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = Rotl(_s3, 45);
        return result;
    }

    /// <summary>Uniform in [0, 1).</summary>
    public float NextFloat() => (NextULong() >> 40) * (1f / (1 << 24));

    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Uniform in [0, <paramref name="count"/>), rejection-sampled (no modulo bias).</summary>
    public int NextInt(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ulong bound = (ulong)count;
        ulong threshold = (0UL - bound) % bound;
        while (true)
        {
            ulong r = NextULong();
            if (r >= threshold) return (int)(r % bound);
        }
    }

    /// <summary>Standard normal (Box-Muller, the spare value cached).</summary>
    public float NextGaussian()
    {
        if (_hasSpare)
        {
            _hasSpare = false;
            return _spareGaussian;
        }
        double u1 = 1.0 - NextDouble();
        double u2 = NextDouble();
        double r = Math.Sqrt(-2.0 * Math.Log(u1));
        double theta = 2.0 * Math.PI * u2;
        _spareGaussian = (float)(r * Math.Sin(theta));
        _hasSpare = true;
        return (float)(r * Math.Cos(theta));
    }

    /// <summary>Fisher-Yates, in place.</summary>
    public void Shuffle(Span<int> values)
    {
        for (int i = values.Length - 1; i > 0; i--)
        {
            int j = NextInt(i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    const string StateKey = "state";

    /// <summary>Six words (four generator words, the spare Gaussian's bits, whether it is held) as pairs of ints.</summary>
    public void Save(StateWriter w)
    {
        Span<ulong> words = [_s0, _s1, _s2, _s3, BitConverter.SingleToUInt32Bits(_spareGaussian), _hasSpare ? 1UL : 0UL];
        w.Ints(StateKey, System.Runtime.InteropServices.MemoryMarshal.Cast<ulong, int>(words));
    }

    public void Load(StateReader r)
    {
        var ints = r.Ints(StateKey);
        if (ints.Length != 12)
        {
            if (r.Has(StateKey)) r.Diagnostics.Error(StateReader.SizeMismatch, StateKey, $"{ints.Length} state ints are saved, 12 are expected.");
            return;
        }
        var words = System.Runtime.InteropServices.MemoryMarshal.Cast<int, ulong>(ints);
        (_s0, _s1, _s2, _s3) = (words[0], words[1], words[2], words[3]);
        _spareGaussian = BitConverter.UInt32BitsToSingle((uint)words[4]);
        _hasSpare = words[5] != 0;
    }
}
