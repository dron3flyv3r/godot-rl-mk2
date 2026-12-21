using GodotRL.Tensors;

namespace GodotRL.NN.Networks;

/// <summary>Activation layers for a <see cref="Sequential"/>: each a <see cref="Map"/> of its op, one node at its place in the sequence.</summary>
public static class Act
{
    public static Map Relu => Of(Ops.Relu);
    public static Map Tanh => Of(Ops.Tanh);
    public static Map Sigmoid => Of(Ops.Sigmoid);
    public static Map Gelu => Of(Ops.Gelu);
    public static Map Silu => Of(Ops.Silu);

    /// <summary>The activation of <paramref name="op"/> (any elementwise op).</summary>
    public static Map Of(OpKind op) => new(op, callerFile: "", callerLine: 0);
}
