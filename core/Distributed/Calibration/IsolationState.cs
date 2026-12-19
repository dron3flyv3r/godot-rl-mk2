using GodotRL.Discovery;

namespace GodotRL.Distributed.Calibration;

/// <summary>What the copy-isolation check found out about a layout's game copies (<see cref="IsolationVerdict"/>).</summary>
[GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_workers.gd", Member = "Isolation")]
public enum IsolationState : byte
{
    /// <summary>Nothing to check: one copy per worker, copies set by hand, or no agent in a copy.</summary>
    Unchecked,
    /// <summary>Copy 0 played the same next to the other copies as alone.</summary>
    Isolated,
    /// <summary>Copy 0 played differently next to the other copies: they reach it.</summary>
    Leaks,
    /// <summary>The check could not tell: the game does not replay the same from one seed, or the probe did not finish.</summary>
    Inconclusive,
}
