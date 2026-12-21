using GodotRL.Discovery;

namespace GodotRL;

/// <summary>What a learner's window does while an update runs: carry on with the previous weights, or pause the scene.</summary>
[GdMirror("res://addons/godot_rl/training/MultiProcess/inspector/rl_multi_process_inspector.gd", Member = "PreviewDuringUpdate")]
public enum RLPreviewDuringUpdate { KeepRunning, Pause }
