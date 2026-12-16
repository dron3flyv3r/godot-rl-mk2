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
