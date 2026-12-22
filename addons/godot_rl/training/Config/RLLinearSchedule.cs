using Godot;
using GodotRL.Config;

namespace GodotRL;

/// <summary>
/// Moves a setting in a straight line from its value to its value times <b>End Factor</b>, over the Academy's
/// <b>Total Steps</b>.
/// </summary>
[GlobalClass]
public partial class RLLinearSchedule : RLSchedule
{
    /// <summary>The value at the last step, as a share of the start value. 0 falls to zero, 1 stays the same.</summary>
    [Export(PropertyHint.Range, "0,1,0.01,or_greater")] public double EndFactor { get; set; }

    public override Schedule ToCore(double start) => Schedule.Linear(start, start * EndFactor);
}
