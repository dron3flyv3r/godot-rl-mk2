using Godot;
using GodotRL.Config;

namespace GodotRL;

/// <summary>
/// How a setting changes while training runs, such as a learning rate that falls. It is set relative to the setting's
/// own value, so one schedule fits any setting.
/// <para>A generated config leaf has one optional slot per schedule.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLSchedule : Resource
{
    /// <summary>
    /// The C# schedule for a setting that begins at <paramref name="start"/>. Override it to make a schedule of your own.
    /// </summary>
    public abstract Schedule ToCore(double start);
}
