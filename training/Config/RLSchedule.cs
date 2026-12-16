using Godot;
using GodotRL.Config;

namespace GodotRL;

/// <summary>
/// How a hyperparameter changes over the run, as a shape relative to its start value, so one resource ("decay to
/// zero") fits any hyperparameter. A generated config leaf has one optional slot per schedule.
/// </summary>
[GlobalClass]
public abstract partial class RLSchedule : Resource
{
    public abstract Schedule ToCore(double start);
}

/// <summary>From the start value to <c>start × EndFactor</c> over the run (EndFactor 0: decay to zero).</summary>
[GlobalClass]
public partial class RLLinearSchedule : RLSchedule
{
    [Export(PropertyHint.Range, "0,1,0.01,or_greater")] public double EndFactor { get; set; }

    public override Schedule ToCore(double start) => Schedule.Linear(start, start * EndFactor);
}
