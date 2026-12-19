namespace GodotRL.Distributed.Layout;

/// <summary>
/// One trial of a calibration: the layout, its speed and its speed against one process, or why it could not be measured
/// (<see cref="Failure"/>; the speeds are then 0 and the search skipped the layout).
/// </summary>
public readonly record struct CalibrationTrial(WorkerLayout Layout, float StepsPerSecond, float Speedup, string? Failure = null)
{
    public bool Failed => Failure is not null;
}
