using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>Keys of the Dictionary an agent core's <c>observation_spec()</c> returns.</summary>
[GdMirror("res://addons/godot_rl/runtime/agents/spec_keys.gd", Member = "RLObservationSpec")]
internal static class ObservationSpecKeys
{
    public const string Size = "size", Names = "names", Tensors = "tensors";
    /// <summary>Keys of one entry of <see cref="Tensors"/>.</summary>
    public const string TensorName = "name", TensorShape = "shape", TensorIsImage = "is_image";
}
