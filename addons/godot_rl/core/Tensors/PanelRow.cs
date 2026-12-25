using System;
using System.Numerics;

namespace GodotRL.Tensors;

/// <summary>One row of a panel (<see cref="MicroKernel.Width"/> values).</summary>
internal readonly struct PanelRow(Vector<float> first, Vector<float> second)
{
    public readonly Vector<float> First = first;
    public readonly Vector<float> Second = second;

    /// <summary>Added to anything, it changes no bit: x + -0 is x, also for x = -0.</summary>
    public static PanelRow Nothing => new(new Vector<float>(-0f), new Vector<float>(-0f));

    public static PanelRow Read(ReadOnlySpan<float> values) =>
        new(new Vector<float>(values), new Vector<float>(values[Vector<float>.Count..]));
}
