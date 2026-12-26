using GodotRL.NN;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>One tensor of a layer: its weight, its bias, or a value it keeps but does not train.</summary>
public sealed record LayerParameter(string Name, ParamSpec Spec, Tensor Value)
{
    /// <summary>Added to a unit rather than multiplied with its inputs, so it says something else than the weights do.</summary>
    public bool IsOffset => Spec.Role is ParamRole.Bias or ParamRole.Shift;

    public void Deconstruct(out string name, out Tensor value) => (name, value) = (Name, Value);
}
