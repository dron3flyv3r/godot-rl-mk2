using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>
/// Keys of the Dictionary an agent core's <c>action_spec()</c> returns: <see cref="Branches"/> holds the branches in
/// the model header's form, which <c>ActionSpec.ReadJson</c> reads.
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/agents/spec_keys.gd", Member = "RLActionBranchKeys")]
internal static class ActionBranchKeys
{
    public const string Branches = "branches";
    public const string Name = "name", Kind = "kind", Size = "size", Low = "low", High = "high", Labels = "labels", Head = "head";
    /// <summary>Values of <see cref="Kind"/>.</summary>
    public const string Discrete = "discrete", Continuous = "continuous";
}
