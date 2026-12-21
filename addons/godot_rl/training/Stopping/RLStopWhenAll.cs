using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>Ends training once every stop condition among its children is met at the same check.</summary>
[GlobalClass]
public partial class RLStopWhenAll : RLStopConditionGroup
{
    protected override StopCondition Combine(StopCondition[] members) => new AllOf(members);
}
