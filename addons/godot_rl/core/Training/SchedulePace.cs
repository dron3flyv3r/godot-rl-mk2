namespace GodotRL.Training;

/// <summary>
/// How far the schedules of a trainer may be, set by its session before each update. An update can run in the background
/// while other sessions take steps, so it must not ask them itself.
/// </summary>
internal sealed class SchedulePace
{
    /// <summary>The steps of the slowest session this one ends with; null when it trains alone.</summary>
    public long? SlowestSteps { get; set; }
}
