using Godot;
using GodotRL.Distributed.Calibration;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>This machine's calibrated layouts, in the game's user folder (<see cref="LayoutCache.Format.Path"/>).</summary>
public static class UserLayouts
{
    public static LayoutCache Open() => new(ProjectSettings.GlobalizePath(LayoutCache.Format.Path));
}
