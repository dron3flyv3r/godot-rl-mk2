using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One trained parameter of a layer, copied out once.</summary>
sealed class ParameterValues(LayerRef layer, LayerParameter parameter)
{
    public LayerRef Layer => layer;
    public string Name => parameter.Name;
    public bool IsOffset => parameter.IsOffset;
    public IReadOnlyList<int> Shape { get; } = parameter.Value.Shape.ToArray();
    public IReadOnlyList<float> Values { get; } = parameter.Value.ToArray();
    public bool IsMatrix => Shape.Count == 2;
    public string ShapeText => string.Join(" × ", Shape);

    /// <summary>The layers keep one unit (or filter, or gate) for each step of the last axis.</summary>
    public int Units => Shape.Count == 0 ? 1 : Shape[^1];
    public string Title => $"{Layer.Label}, {Name}";
}
