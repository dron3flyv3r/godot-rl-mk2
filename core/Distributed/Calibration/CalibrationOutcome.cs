using System;
using System.Collections.Generic;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Status;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What a calibration decided: the layout, its speed-up against one process, the trials behind it, and the floor cap
/// (when the update size stopped the search, the workers of the next layout up and the speed-up it would have given). <see cref="Failure"/>
/// is set when not even one process could be measured; the layout is then one process (<c>1 × 1</c>).
/// </summary>
public sealed record CalibrationOutcome(WorkerLayout Layout, float Speedup, int AgentsPerCopy, IReadOnlyList<CalibrationTrial> Trials,
    int? CappedAtWorkers, float UncappedSpeedup, bool CopiesLeak, DateTimeOffset CalibratedAt, string? Failure = null)
{
    public bool Succeeded => Failure is null;
    /// <summary>With the cap: the workers of the layout the cap stopped (the one <see cref="UncappedSpeedup"/> was measured with).</summary>
    public int? NextWorkers { get; init; }

    /// <summary>
    /// Shows the outcome in the run's workers section: when it was measured, its speed-up and the cap. The layout itself
    /// is the learner's to show, once it begins with it (<c>Learner.Begin</c>).
    /// </summary>
    public void ApplyTo(LearnerStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        status.CalibratedAt = CalibratedAt;
        status.Speedup = Speedup;
        status.CappedAtWorkers = CappedAtWorkers;
        status.UncappedSpeedup = CappedAtWorkers is null ? 0f : UncappedSpeedup;
        status.NextWorkers = CappedAtWorkers is null ? null : NextWorkers;
        status.Calibration = null;
    }
}
