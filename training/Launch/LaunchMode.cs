using GodotRL.Discovery;

namespace GodotRL;

/// <summary>
/// What a launch does with a scene: train it, check it (a preflight: a few random-action steps, no run folder), or
/// play it without training. Mirrored as <c>LaunchRequest.LaunchMode</c> (training/Launch/launch_request.gd).
/// </summary>
[GdMirror("res://addons/godot_rl/training/Launch/launch_request.gd")]
public enum LaunchMode { Train = 0, Preflight = 1, Play = 2 }
