using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.Academy;

/// <summary>What the agents of one behavior run under, as the model its session writes will record it.</summary>
internal static class BehaviorConditions
{
    internal static readonly DiagnosticCode MixedDecisionPeriods = new("training.mixed_decision_periods");

    /// <summary>
    /// The decision period every agent of <paramref name="plan"/> shares. Agents that differ train one policy on mixed
    /// timings: that is <c>training.mixed_decision_periods</c> (a warning) and the model records no period.
    /// </summary>
    public static TrainingConditions? Of(BehaviorPlan plan, DiagnosticList diagnostics)
    {
        int period = plan.Agents[0].DecisionPeriod;
        foreach (var agent in plan.Agents)
        {
            if (agent.DecisionPeriod == period) continue;
            diagnostics.Warn(MixedDecisionPeriods, plan.Behavior.Resource.ResourcePath,
                $"The agents of behavior '{plan.Name}' decide every {period} and every {agent.DecisionPeriod} physics ticks; the model records no decision period.");
            return null;
        }
        return new TrainingConditions(period);
    }
}
