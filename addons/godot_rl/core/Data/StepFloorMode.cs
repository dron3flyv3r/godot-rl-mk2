using GodotRL.Discovery;

namespace GodotRL.Data;

/// <summary>
/// How the per-agent step floor of an on-policy update is set: asked of the algorithm, none, or a fixed count. Mirrored
/// as <c>RLRunUpdateSize.FloorMode</c>.
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_update_size.gd", Member = "FloorMode")]
public enum StepFloorMode : byte { Auto, Off, Fixed }
