using System;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.Academy;

/// <summary>What the agents of one behavior run under, as the model its session writes will record it.</summary>
internal static class BehaviorConditions
{
    internal static readonly DiagnosticCode MixedDecisionPeriods = new("training.mixed_decision_periods", Severity.Warning,
        "The agents of one behavior decide at different rates (Decision Period or repeat actions differ).",
        "Give every agent of a behavior the same Decision Period and repeat setting, or remove their overrides so they use the behavior's.");

    /// <summary>
    /// The decision period and action repeat every agent of <paramref name="plan"/> shares, at the physics ticks per
    /// second of game time (a sped-up training run ticks faster in real time, not in game time). Agents that differ train one policy on mixed timings: that is <c>training.mixed_decision_periods</c> (a
    /// warning) and the model records no conditions.
    /// </summary>
    public static TrainingConditions? Of(BehaviorPlan plan, DiagnosticList diagnostics)
    {
        int period = plan.Agents[0].DecisionPeriod;
        bool repeat = plan.Agents[0].RepeatActions;
        foreach (var agent in plan.Agents)
        {
            if (agent.DecisionPeriod == period && agent.RepeatActions == repeat) continue;
            diagnostics.Warn(MixedDecisionPeriods, plan.Behavior.Resource.ResourcePath,
                $"The agents of behavior '{plan.Name}' decide every {period} and every {agent.DecisionPeriod} physics ticks (repeating actions: {repeat} and {agent.RepeatActions}); the model records no decision conditions.");
            return null;
        }
        return new TrainingConditions(period, repeat, GameTicksPerSecond());
    }

    static int GameTicksPerSecond() =>
        Engine.TimeScale > 0 ? Math.Max(1, (int)Math.Round(Engine.PhysicsTicksPerSecond / Engine.TimeScale)) : Engine.PhysicsTicksPerSecond;
}
