using System;
using Godot;

namespace GodotRL.Academy;

/// <summary>Scope over tick rate, time scale and max physics steps; disposing restores them.</summary>
internal sealed class EngineSpeed
{
    /// <summary>
    /// Runs physics <paramref name="scale"/> times faster with the same step length: the tick rate is scaled, the
    /// time scale follows the tick rate actually reached, and a frame may run that many more physics steps.
    /// </summary>
    public IDisposable Apply(float scale)
    {
        var saved = new Restore(Engine.PhysicsTicksPerSecond, Engine.TimeScale, Engine.MaxPhysicsStepsPerFrame);
        int ticks = Math.Max(1, (int)MathF.Round(saved.Ticks * scale));
        Engine.PhysicsTicksPerSecond = ticks;
        Engine.TimeScale = (double)ticks / saved.Ticks;
        Engine.MaxPhysicsStepsPerFrame = Math.Max(saved.MaxSteps, (int)MathF.Ceiling(saved.MaxSteps * scale));
        return saved;
    }

    sealed record Restore(int Ticks, double TimeScale, int MaxSteps) : IDisposable
    {
        public void Dispose()
        {
            Engine.PhysicsTicksPerSecond = Ticks;
            Engine.TimeScale = TimeScale;
            Engine.MaxPhysicsStepsPerFrame = MaxSteps;
        }
    }
}
