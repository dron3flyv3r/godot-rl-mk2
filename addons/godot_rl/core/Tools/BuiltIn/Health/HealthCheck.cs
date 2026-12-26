using GodotRL.Discovery;

namespace GodotRL.Tools.BuiltIn;

/// <summary>
/// One sign that training goes wrong, shown by Training health. A new check is one public class that derives from this; nothing lists
/// them. Its <see cref="Descriptor.Label"/> is the heading.
/// </summary>
public abstract class HealthCheck : Descriptor
{
    /// <summary>What the run's metrics say about this sign; null when the run lacks what the check needs, which keeps it off the page.</summary>
    public abstract HealthReading? Read(HealthHistory history);
}
