using Godot;
using GodotRL.Config;

namespace GodotRL;

/// <summary>From the start value to <c>start × EndFactor</c> over the run (EndFactor 0: decay to zero).</summary>
[GlobalClass]
public partial class RLLinearSchedule : RLSchedule
{
    [Export(PropertyHint.Range, "0,1,0.01,or_greater")] public double EndFactor { get; set; }

    public override Schedule ToCore(double start) => Schedule.Linear(start, start * EndFactor);
}
