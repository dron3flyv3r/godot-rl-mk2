using System;
using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// Tells a run that trains from one whose game died without saying so: run.json is written again after every update, so
/// one that says running but went silent was left behind. The editor's <c>run_folder.gd</c> applies the same rule.
/// </summary>
[GdMirror("res://addons/godot_rl/editor/common/run_folder.gd", Member = "RLLiveness")]
public static class RunLiveness
{
    public const int SilenceSeconds = 120;

    /// <summary>Whether a run.json last written at <paramref name="updated"/> (UTC) was still being written at <paramref name="now"/>.</summary>
    public static bool IsFresh(DateTime updated, DateTime now) => (now - updated).TotalSeconds < SilenceSeconds;
}
