using System;
using GodotRL.Actions;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The actions of the isolation probe: a fixed pseudo-random action per agent and decision, the same in every process, so
/// two runs of one scene and seed can only differ when something reaches the agent's copy. An agent is known by a key from
/// its scene path (<see cref="KeyOf"/>). A discrete value is an allowed index of its mask; a continuous value is a unit
/// value in [-1, 1]. Both go to agent units through the branch's own head (<see cref="ActionHeadKind.ToAgent"/>), so any
/// head kind works. Allocates nothing.
/// </summary>
public static class ScriptedActions
{
    /// <summary>A stable key for an agent (its node path): FNV-1a over the text, the same in every process.</summary>
    public static ulong KeyOf(ReadOnlySpan<char> path)
    {
        ulong hash = 14695981039346656037ul;
        foreach (char c in path)
        {
            hash ^= c;
            hash = unchecked(hash * 1099511628211ul);
        }
        return hash;
    }

    /// <summary>
    /// Writes decision <paramref name="decision"/> of the agent with <paramref name="agent"/> as its key into
    /// <paramref name="agentUnits"/> (<see cref="ActionLayout.ValueSize"/> values), honoring <paramref name="mask"/>
    /// (<see cref="ActionLayout.MaskSize"/> bytes, 1 = allowed; empty when the layout has none). <paramref name="stored"/>
    /// is scratch of the same size.
    /// </summary>
    public static void Fill(ActionLayout layout, ulong agent, int decision, ReadOnlySpan<byte> mask, Span<float> stored, Span<float> agentUnits)
    {
        ArgumentNullException.ThrowIfNull(layout);
        foreach (ref readonly var slot in layout.Slots)
        {
            var values = stored.Slice(slot.Value, slot.ValueSize);
            bool discrete = (slot.Head.Caps & HeadCaps.Discrete) != 0;
            var allowed = mask.Length >= slot.Mask + slot.MaskSize ? mask.Slice(slot.Mask, slot.MaskSize) : ReadOnlySpan<byte>.Empty;
            for (int i = 0; i < values.Length; i++)
            {
                ulong draw = Mix(agent, decision, slot.Value + i);
                values[i] = discrete ? Choose(draw, allowed, layout.Spec.Branches[slot.Index].Size) : Unit(draw);
            }
            slot.Head.ToAgent(slot, values, agentUnits.Slice(slot.Value, slot.ValueSize));
        }
    }

    /// <summary>The allowed index <paramref name="draw"/> picks among <paramref name="choices"/>; index 0 when the mask allows none.</summary>
    static float Choose(ulong draw, ReadOnlySpan<byte> allowed, int choices)
    {
        if (allowed.IsEmpty) return choices > 0 ? (float)(draw % (ulong)choices) : 0f;
        int open = 0;
        foreach (byte bit in allowed) open += bit != 0 ? 1 : 0;
        if (open == 0) return 0f;
        int pick = (int)(draw % (ulong)open);
        for (int i = 0; i < allowed.Length; i++)
        {
            if (allowed[i] == 0) continue;
            if (pick-- == 0) return i;
        }
        return 0f;
    }

    static float Unit(ulong draw) => (draw >> 40) * (2f / (1 << 24)) - 1f;

    /// <summary>SplitMix64 over the agent key, the decision and the value index.</summary>
    static ulong Mix(ulong agent, int decision, int value)
    {
        ulong x = unchecked(agent + (ulong)decision * 0x9E3779B97F4A7C15ul + (ulong)value * 0xD1B54A32D192ED03ul);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9ul);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBul);
        return x ^ (x >> 31);
    }
}
