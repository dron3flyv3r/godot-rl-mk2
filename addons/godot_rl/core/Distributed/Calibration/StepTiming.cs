using System;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Where the time of one game tick goes in a one-process run, as the scene check measured it, averaged over <paramref name="Ticks"/>
/// ticks: the whole tick (the game's physics and scripts, and the plugin's own work), and the part spent in the policy's
/// inference. The rest is the game.
/// </summary>
public readonly record struct StepTiming(double TickSeconds, double InferenceSeconds, int Ticks)
{
    /// <summary>The share of a tick spent in the game itself (physics, scripts): 0 to 1.</summary>
    public double GameShare => TickSeconds <= 0 ? 0 : Math.Clamp(1 - InferenceSeconds / TickSeconds, 0, 1);
}
