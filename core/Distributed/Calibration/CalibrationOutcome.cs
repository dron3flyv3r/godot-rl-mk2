using System;
using System.Collections.Generic;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Status;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What a calibration decided: the layout, its speed-up against one process, the trials behind it, and the floor cap
/// (when the update size stopped the search, the speed-up the next layout up would have given). <see cref="Failure"/>
/// is set when not even one process could be measured; the layout is then one process (<c>1 × 1</c>).
/// </summary>
public sealed record CalibrationOutcome(WorkerLayout Layout, float Speedup, int AgentsPerCopy, IReadOnlyList<CalibrationTrial> Trials,
    int? CappedAtWorkers, float UncappedSpeedup, bool CopiesLeak, DateTimeOffset CalibratedAt, string? Failure = null)
{
    public bool Succeeded => Failure is null;

    /// <summary>Shows the outcome in the run's workers section: the layout, where it came from, its speed-up and the cap.</summary>
    public void ApplyTo(LearnerStatus status)
    {
        status.Layout = Layout;
        status.Origin = LayoutOrigin.Auto;
        status.CalibratedAt = CalibratedAt;
        status.Speedup = Speedup;
        status.CappedAtWorkers = CappedAtWorkers;
        status.UncappedSpeedup = CappedAtWorkers is null ? 0f : UncappedSpeedup;
        status.Calibration = null;
    }
}
