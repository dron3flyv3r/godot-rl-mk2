using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.NN.Graphs;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>A model file as a network that can be looked into: its layers, weights, forward pass and (through the tape) gradients.</summary>
public sealed class ModelNetwork
{
    public string Path => throw new NotImplementedException();
    public ModelHeader Header => throw new NotImplementedException();
    public GraphNetwork Network => throw new NotImplementedException();

    /// <summary>The nodes with trained weights, in graph order.</summary>
    public IReadOnlyList<LayerRef> Layers => throw new NotImplementedException();

    /// <summary>The layer's parameters by name, with their shapes.</summary>
    public IReadOnlyList<(string Name, Tensor Value)> Weights(LayerRef layer) => throw new NotImplementedException();

    /// <summary>The policy head's raw parameters, one row per observation row; memory starts fresh.</summary>
    public Tensor Parameters(Tensor observations) => throw new NotImplementedException();

    public static ModelNetwork Load(string path, DiagnosticList diagnostics) => throw new NotImplementedException();
}
