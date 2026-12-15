using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>Whether actor and critics share a torso.</summary>
public enum Sharing : byte { Shared, Separate }

/// <summary>One observation input's encoder layers (none built in yet: the vector input feeds the torso).</summary>
public sealed record EncoderSpec(ObservationKey Input, IReadOnlyList<LayerSettings> Layers);

/// <summary>
/// Encoders, torso, memory and sharing: the simple form of a network. <see cref="Compile"/> is the one
/// template compiler. Per branch group: streams, join, torso, memory, then one output per head. A head's
/// parameter row follows the action layout: per branch, its computed values from a linear node and its
/// learned values (a Gaussian's log std) from a trained <c>constant</c> node, joined by <c>concat</c>.
/// </summary>
public sealed record NetworkTemplate(
    IReadOnlyList<EncoderSpec> Encoders,
    IReadOnlyList<LayerSettings> Torso,
    LayerSettings? Memory,
    Sharing Sharing)
{
    public static NetworkTemplate Mlp(int[] hidden, OpKind activation, Sharing sharing = Sharing.Separate) =>
        throw new NotImplementedException();

    public static NetworkTemplate Mlp(params int[] hidden) => Mlp(hidden, Ops.Tanh);

    public NetworkGraph Compile(ObservationSpec inputs, IReadOnlyList<Head> heads, ActionLayout actions, DiagnosticList diagnostics) =>
        throw new NotImplementedException();

    /// <summary>The template a graph was compiled from, read from its tags only; null when it is not one.</summary>
    public static NetworkTemplate? FromGraph(NetworkGraph graph) => throw new NotImplementedException();
}
