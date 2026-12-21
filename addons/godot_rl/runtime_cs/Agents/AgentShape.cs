using GodotRL.Actions;
using GodotRL.Observations;

namespace GodotRL.Bridge;

/// <summary>
/// Widths of an agent's rows: observation floats, mask bytes and action values in agent units, as an action layout
/// sizes them (<see cref="ActionLayout.MaskSize"/>, <see cref="ActionLayout.ValueSize"/>).
/// </summary>
internal readonly record struct AgentShape(int ObservationWidth, int MaskWidth, int ActionWidth)
{
    public static AgentShape Of(ObservationSpec observation, ActionLayout actions) =>
        new(observation.TotalSize, actions.MaskSize, actions.ValueSize);
}
