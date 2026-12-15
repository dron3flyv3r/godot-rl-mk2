using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.NN.Graphs;

/// <summary>
/// Which heads share a torso: all (<see cref="Shared"/>), actor apart from critics (<see cref="Separate"/>), or
/// every critic head on a torso of its own (<see cref="PerHead"/>: twin Q critics). Mirrored as
/// <c>RLTemplateNetwork.Sharing</c> when that resource lands.
/// </summary>
public enum Sharing : byte { Shared = 0, Separate = 1, PerHead = 2 }

/// <summary>
/// One observation input's encoder layers. Any layer settings work (a conv layer from outside, found by the
/// catalog); a tensor input without an encoder is flattened. The vector input feeds the join directly.
/// </summary>
public sealed record EncoderSpec(ObservationKey Input, IReadOnlyList<LayerSettings> Layers);

/// <summary>
/// Encoders, torso, memory and sharing: the simple form of a network. <see cref="Compile"/> is the one
/// template compiler. Per stream: each observation input through its <see cref="EncoderSpec"/> layers (generic
/// over <see cref="LayerSettings"/>), then a join, the torso, memory, then one output per head. A head's
/// <see cref="Head.ExtraInputs"/> (the action of a Q head) join that head's stream before its torso. A
/// head sized by the actions gets the action layout's parameter row: per branch, its computed values from a
/// linear node and its learned values (a Gaussian's log std) from a trained <c>constant</c> node, joined by
/// <c>concat</c>.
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
