using System;

namespace GodotRL.Tensors;

/// <summary>What a <see cref="BackwardRule"/> reads.</summary>
public readonly ref struct BackwardContext
{
    internal BackwardContext(ReadOnlySpan<Tensor> inputs, Tensor output, Tensor grad, in OpArgs args, Tensor? saved)
    {
        Inputs = inputs;
        Output = output;
        Grad = grad;
        Args = args;
        Saved = saved;
    }

    public ReadOnlySpan<Tensor> Inputs { get; }
    public Tensor Output { get; }
    public Tensor Grad { get; }
    public OpArgs Args { get; }
    /// <summary>Indices or columns the forward pass kept (max-axis indices).</summary>
    public Tensor? Saved { get; }
}
