using System;

namespace GodotRL.NN.Layers;

/// <summary>Palette group of a layer type.</summary>
public enum LayerCategory : byte { Input, Dense, Convolution, Memory, Shape, Math, Blocks, Output, Custom }

/// <summary>How a layer reaches a model file.</summary>
public enum LayerExport : byte
{
    /// <summary>Lowered to primitive ops (the default).</summary>
    Operations,
    /// <summary>Written as one node; a GDScript kernel with the same id exists.</summary>
    Node,
}

/// <summary>What a graph input node reads. Written in files as <c>observation</c>, <c>setting</c>, <c>episode_start</c>, <c>state</c>.</summary>
public enum InputSource : byte { Observation, Setting, EpisodeStart, State }

/// <summary><c>[Layer("id")]</c> on a <see cref="LayerModule{TSettings}"/>: the class is a layer type.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LayerAttribute(string id) : Attribute
{
    public string Id { get; } = id;
    public string? Name { get; init; }
    public LayerCategory Category { get; init; } = LayerCategory.Custom;
    public int Inputs { get; init; } = 1;
    public int MinInputs { get; init; }
    public int MaxInputs { get; init; }
    public LayerExport Export { get; init; } = LayerExport.Operations;
    /// <summary>
    /// The output has the input's units: value i of the last axis is input i's, transformed or normalized (an activation, a normalization,
    /// a pool over the grid). A tool that switches a unit off then follows it through this layer. Of several inputs, all but one are stored values.
    /// </summary>
    public bool KeepsUnits { get; init; }
    /// <summary>Accepts inputs with variable dimensions (not built yet).</summary>
    public bool VariableDims { get; init; }
}
