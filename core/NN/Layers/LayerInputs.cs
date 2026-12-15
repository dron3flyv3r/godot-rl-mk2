using System;
using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>A layer's input tensors.</summary>
public readonly struct LayerInputs
{
    readonly Tensor? _single;
    readonly Tensor[]? _many;

    public LayerInputs(Tensor input) { _single = input; _many = null; }
    public LayerInputs(Tensor[] inputs) { _single = null; _many = inputs; }

    public int Count => _many?.Length ?? (_single is null ? 0 : 1);
    public Tensor this[int index] => _many is not null ? _many[index]
        : index == 0 && _single is not null ? _single : throw new ArgumentOutOfRangeException(nameof(index));
}
