using Godot;
using GodotRL.Distributed.Calibration;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>Where this machine's calibrated layouts are kept: <c>user://godot_rl/layouts.json</c>.</summary>
public static class UserLayouts
{
    public const string Path = "user://godot_rl/layouts.json";

    public static LayoutCache Open(CalibrationBudget budget) => new(ProjectSettings.GlobalizePath(Path), budget);
}
