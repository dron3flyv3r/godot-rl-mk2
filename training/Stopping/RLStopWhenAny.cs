using Godot;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// Ends training once any stop condition among its children is met. Beside the Academy's other conditions this is
/// what they do anyway; inside an <see cref="RLStopWhenAll"/> it makes one "either" part of the "all".
/// </summary>
[GlobalClass]
public partial class RLStopWhenAny : RLStopConditionGroup
{
    protected override StopCondition Combine(StopCondition[] members) => new AnyOf(members);
}
