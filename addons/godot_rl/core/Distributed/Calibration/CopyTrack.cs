using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// One agent of copy 0 during the isolation probe: at each of its decisions, the reward it got since the last one and
/// a sketch of what it observed (<see cref="Width"/> numbers: the observation's sum and two fixed random projections, so a
/// change in any value shows without sending the whole observation). Named by the copies node it is in and its path inside
/// copy 0, which are the same in every process that runs the scene.
/// </summary>
public sealed class CopyTrack
{
    /// <summary>Numbers per decision: reward, observation sum, two observation projections.</summary>
    public const int Width = 4;

    readonly List<float> _values = new();

    public CopyTrack(string copies, string agent)
    {
        ArgumentNullException.ThrowIfNull(copies);
        ArgumentNullException.ThrowIfNull(agent);
        Copies = copies;
        Agent = agent;
    }

    /// <summary>The copies node (its scene path) whose copy 0 holds the agent.</summary>
    public string Copies { get; }
    /// <summary>The agent's path inside copy 0.</summary>
    public string Agent { get; }
    public int Decisions => _values.Count / Width;
    /// <summary>Every decision's numbers, one after the other.</summary>
    public ReadOnlySpan<float> Values => CollectionsMarshal.AsSpan(_values);

    public ReadOnlySpan<float> Decision(int index) => Values.Slice(index * Width, Width);

    /// <summary>Records one decision: the reward since the agent's last decision and what it observes now.</summary>
    public void Add(float reward, ReadOnlySpan<float> observation)
    {
        float sum = 0f, first = 0f, second = 0f;
        for (int i = 0; i < observation.Length; i++)
        {
            float value = observation[i];
            sum += value;
            first += Weight(1, i) * value;
            second += Weight(2, i) * value;
        }
        _values.Add(reward);
        _values.Add(sum);
        _values.Add(first);
        _values.Add(second);
    }

    /// <summary>Decision numbers read back from the wire (<see cref="CopyTrace.Read"/>).</summary>
    internal void AddValues(ReadOnlySpan<float> values)
    {
        if (values.Length % Width != 0) throw new ArgumentException($"A track holds {Width} numbers per decision.", nameof(values));
        foreach (float value in values) _values.Add(value);
    }

    /// <summary>A fixed weight in [-1, 1) for observation value <paramref name="index"/> of projection <paramref name="projection"/> (a SplitMix32 hash).</summary>
    static float Weight(int projection, int index)
    {
        uint x = unchecked((uint)index * 0x9E3779B9u + (uint)projection * 0x85EBCA6Bu);
        x ^= x >> 16;
        x = unchecked(x * 0x7FEB352Du);
        x ^= x >> 15;
        x = unchecked(x * 0x846CA68Bu);
        x ^= x >> 16;
        return (x >> 8) * (2f / (1 << 24)) - 1f;
    }
}
