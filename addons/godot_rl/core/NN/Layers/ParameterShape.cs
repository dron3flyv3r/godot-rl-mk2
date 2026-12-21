using GodotRL.Tensors;

namespace GodotRL.NN.Layers;

/// <summary>A trainable parameter of a layer, as <see cref="LayerType.Analyze"/> finds it: its name in the layer
/// (<c>weight</c>, <c>bias</c>) and its shape.</summary>
public sealed record ParameterShape(string Name, Shape Shape);
