using System;
using GodotRL.Diagnostics;
using GodotRL.Seeding;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>What the memory layers share: their weight init and their input check.</summary>
internal static class MemoryInit
{
    public static void Orthogonal(Tensor value, Rng rng) => Init.Orthogonal(value, rng, 1f);

    /// <summary>The size of a rank-1 input, with at least one unit; <c>layer.bad_input</c> otherwise.</summary>
    public static int FlatInput(int units, ShapeList inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count != 1) throw Problem($"Takes 1 input; got {inputs.Count}.");
        if (inputs[0].Rank != 1 || !inputs[0].IsFixed) throw Problem($"Takes a flat input; got {inputs[0]}: add a flatten layer before it.");
        if (units < 1) throw Problem($"Needs at least one unit; got {units}.");
        return inputs[0][0];
    }

    static DiagnosticException Problem(string message) => DiagnosticException.Of(LayerModule<LayerSettings>.BadInput, "", message);
}
