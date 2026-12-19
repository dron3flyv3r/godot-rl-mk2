using GodotRL.Discovery;

namespace GodotRL.Distributed.Layout;

/// <summary>
/// Where a run's layout came from: set by hand, picked by calibration (now or from the cache), or both, when one of the
/// two numbers was set by hand and calibration picked the other.
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_workers.gd", Member = "Origin")]
public enum LayoutOrigin : byte
{
    Fixed,
    Auto,
    /// <summary>One number (workers or copies per worker) set by hand, the other calibrated.</summary>
    Mixed,
}
