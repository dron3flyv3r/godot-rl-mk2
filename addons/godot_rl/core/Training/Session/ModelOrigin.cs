using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// Header metadata keys a training run writes into every model it saves, so a model copied out of its run still names
/// where it came from. <see cref="VerifiedBy"/> names the runtime that checked the file acts like the trained policy
/// (a file that fails the check is never written). The editor's <c>model_info.gd</c> reads the same keys.
/// </summary>
[GdMirror("res://addons/godot_rl/editor/common/model_info.gd", Member = "RLOriginKeys")]
public static class ModelOrigin
{
    public const string Run = "origin_run", Behavior = "origin_behavior", Scene = "origin_scene", Steps = "origin_steps",
        Reward = "origin_reward", Rating = "origin_rating", VerifiedBy = "verified_by";

    /// <summary>The <see cref="VerifiedBy"/> value of a file checked by the C# runtime.</summary>
    public const string CSharpRuntime = "csharp";
}
