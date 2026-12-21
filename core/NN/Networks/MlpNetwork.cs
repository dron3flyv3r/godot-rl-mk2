using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Tracing;
using GodotRL.Tensors;

namespace GodotRL.NN.Networks;

/// <summary>
/// The template network: every observation input (tensors flattened) joined, then a torso of linear layers, then
/// optionally memory. In a stream with the action (a Q critic) the action joins before the torso. The algorithms'
/// defaults are this network with their own settings.
/// </summary>
public sealed class MlpNetwork : Network
{
    public MlpNetwork(IReadOnlyList<int> hiddenLayers, OpKind activation, int memoryUnits = 0)
    {
        ArgumentNullException.ThrowIfNull(hiddenLayers);
        ArgumentNullException.ThrowIfNull(activation);
        ArgumentOutOfRangeException.ThrowIfNegative(memoryUnits);
        HiddenLayers = hiddenLayers.ToArray();
        Activation = activation;
        MemoryUnits = memoryUnits;
    }

    public IReadOnlyList<int> HiddenLayers { get; }
    public OpKind Activation { get; }
    /// <summary>The LSTM's units; 0 for no memory.</summary>
    public int MemoryUnits { get; }

    public override string Summary =>
        $"MLP {string.Join(", ", HiddenLayers)}, {Activation.Id}" + (MemoryUnits > 0 ? $", LSTM {MemoryUnits}" : "");

    Mlp _torso = null!;
    Lstm? _memory;

    protected override void Build()
    {
        _torso = new Mlp(HiddenLayers, Activation);
        _memory = MemoryUnits > 0 ? new Lstm(MemoryUnits) : null;
    }

    public override Symbol Forward(NetworkInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var parts = inputs.Observations().Select(x => x.Shape is { Rank: > 1 } ? x.Flatten() : x).ToList();
        if (inputs.HasAction) parts.Add(inputs.Action);
        var x = parts.Count == 1 ? parts[0] : Symbol.Concat([.. parts]);
        x = _torso.Forward(x);
        return _memory is null ? x : _memory.Forward(x);
    }
}
