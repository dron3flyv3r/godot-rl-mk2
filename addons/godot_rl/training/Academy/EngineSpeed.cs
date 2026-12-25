using System;
using System.Collections.Generic;
using Godot;

namespace GodotRL.Academy;

/// <summary>
/// Runs the game faster while something trains. The engine has one speed, so every Academy shares this: the fastest scale
/// asked for is in force on top of the game's own speed, and the game's own speed returns when the last scope is disposed.
/// </summary>
internal static class EngineSpeed
{
    static readonly List<Scope> Scopes = [];
    static Values _own, _applied;

    /// <summary>
    /// Runs physics <paramref name="scale"/> times faster with the same step length: the tick rate is scaled, the
    /// time scale follows the tick rate actually reached, and a frame may run that many more physics steps.
    /// </summary>
    public static Scope Apply(float scale)
    {
        if (Scopes.Count == 0) _own = _applied = Values.OfEngine();
        var scope = new Scope(scale);
        Scopes.Add(scope);
        Refresh();
        return scope;
    }

    static void Refresh()
    {
        float scale = Scopes.Count == 0 ? 1f : float.MinValue;
        foreach (var scope in Scopes) scale = Math.Max(scale, scope.Scale);
        var next = Scopes.Count == 0 ? _own : _own.Scaled(scale);
        next.ReplaceIn(Values.OfEngine(), _applied);
        _applied = next;
    }

    /// <summary>One Academy's wish for a faster game, until it is disposed.</summary>
    public sealed class Scope(float scale) : IDisposable
    {
        public float Scale { get; private set; } = scale;

        public void Change(float scale)
        {
            Scale = scale;
            if (Scopes.Contains(this)) Refresh();
        }

        public void Dispose()
        {
            if (Scopes.Remove(this)) Refresh();
        }
    }

    readonly record struct Values(int Ticks, double TimeScale, int MaxSteps)
    {
        public static Values OfEngine() => new(Engine.PhysicsTicksPerSecond, Engine.TimeScale, Engine.MaxPhysicsStepsPerFrame);

        public Values Scaled(float scale)
        {
            int ticks = Math.Max(1, (int)MathF.Round(Ticks * scale));
            return new Values(ticks, TimeScale * ticks / Ticks, Math.Max(MaxSteps, (int)MathF.Ceiling(MaxSteps * scale)));
        }

        /// <summary>Sets the engine to these values, except one the game has set itself since <paramref name="applied"/>.</summary>
        public void ReplaceIn(Values current, Values applied)
        {
            if (current.Ticks == applied.Ticks) Engine.PhysicsTicksPerSecond = Ticks;
            if (current.TimeScale == applied.TimeScale) Engine.TimeScale = TimeScale;
            if (current.MaxSteps == applied.MaxSteps) Engine.MaxPhysicsStepsPerFrame = MaxSteps;
        }
    }
}
