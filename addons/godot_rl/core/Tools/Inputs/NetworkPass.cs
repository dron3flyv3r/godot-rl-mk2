using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>What one forward pass of a <see cref="ModelNetwork"/> gave. It stays valid while other passes run.</summary>
public sealed class NetworkPass
{
    readonly Dictionary<string, Tensor?> _values;

    internal NetworkPass(Tensor parameters, Tensor? nextMemory, IEnumerable<(string Id, Tensor? Value)> values)
    {
        Parameters = parameters;
        NextMemory = nextMemory;
        _values = values.ToDictionary(value => value.Id, value => value.Value, StringComparer.Ordinal);
    }

    /// <summary>The raw parameters of every action, one row for each observation row; gradients flow back to the observations.</summary>
    public Tensor Parameters { get; }

    /// <summary>What the model remembers after each row, [rows, state]; null without memory.</summary>
    public Tensor? NextMemory { get; }

    /// <summary>
    /// A copy of what the layer gave, [rows, ...]: [rows, height, width, filters] for a 2D convolution, [rows, units] for a linear layer. After its
    /// activation, when the layer has one of its own.
    /// </summary>
    public Tensor Of(LayerRef layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return _values.GetValueOrDefault(layer.Id)?.Detach().Copy()
               ?? throw new ArgumentException($"The pass has no values of a layer '{layer.Id}'.", nameof(layer));
    }
}
