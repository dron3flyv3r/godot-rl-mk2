namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Seam: the isolation probe of a calibration trial worker. From the scene's first tick, every agent acts by
/// <see cref="ScriptedActions"/> (the same in every process) while the probe records what copy 0 of each copies node does
/// (<see cref="Trace"/>); then the real policy takes over and the trial measures. The learner compares the trace of a worker
/// that runs one copy with one that runs several (<see cref="CopyIsolation"/>). The trial process's route implements it
/// (<c>CalibrateRoute</c>).
/// </summary>
public interface ICopyProbe
{
    /// <summary>True once the probe ran its ticks or was stopped; the trial measures only from then on.</summary>
    bool IsDone { get; }
    CopyTrace Trace { get; }
    /// <summary>Ends the probe now (it took too long); the trace stays incomplete.</summary>
    void Stop();
}
