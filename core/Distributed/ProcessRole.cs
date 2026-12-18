using GodotRL.Discovery;

namespace GodotRL.Distributed;

/// <summary>A process's role. Mirrored as <c>RL.ProcessRole</c> (same values). The core runs <see cref="Local"/> only.</summary>
[GdMirror("res://addons/godot_rl/runtime/rl.gd")]
public enum ProcessRole : byte { None = 0, Local = 1, Learner = 2, Worker = 3, Calibrate = 4 }
