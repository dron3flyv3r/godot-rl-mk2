using System;
using GodotRL.Actions;
using GodotRL.Observations;

namespace GodotRL.Teams;

/// <summary>One behavior's part in a team: what its members see and do, and how many of them may play at once.</summary>
public sealed record TeamRole
{
    public TeamRole(string behavior, ObservationSpec observation, ActionLayout actions, int slots)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentOutOfRangeException.ThrowIfLessThan(slots, 1);
        (Behavior, Observation, Actions, Slots) = (behavior, observation, actions, slots);
    }

    public string Behavior { get; }
    public ObservationSpec Observation { get; }
    public ActionLayout Actions { get; }
    public int Slots { get; }
}
