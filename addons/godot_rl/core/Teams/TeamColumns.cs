using GodotRL.Data;
using GodotRL.Keys;

namespace GodotRL.Teams;

/// <summary>What ties a step to its team's frames. All frame numbers are rows of the frame table the step travels with.</summary>
public static class TeamColumns
{
    public const int None = -1;

    /// <summary>The team as the step was decided.</summary>
    public static readonly StepColumn<int> Frame = new("step/team_frame");
    /// <summary>The agent's place among its behavior's slots in <see cref="Frame"/>.</summary>
    public static readonly StepColumn<int> Slot = new("step/team_slot");
    /// <summary>The team right after the step; <see cref="None"/> when nothing follows for anyone.</summary>
    public static readonly StepColumn<int> NextFrame = new("step/team_next_frame");
    /// <summary>The agent's place in <see cref="NextFrame"/>; <see cref="None"/> when it no longer plays and its team does.</summary>
    public static readonly StepColumn<int> NextSlot = new("step/team_next_slot");

    internal static void AddTo(StepSpec spec)
    {
        spec.Add(Frame);
        spec.Add(Slot);
        spec.Add(NextFrame);
        spec.Add(NextSlot);
    }
}
