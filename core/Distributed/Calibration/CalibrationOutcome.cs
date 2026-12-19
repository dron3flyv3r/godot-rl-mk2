using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Status;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What a calibration decided: the layout, its speed-up against one process, the trials behind it, and the floor cap
/// (when the update size stopped the search, the workers of the next layout up and the speed-up it would have given), and
/// what the copy-isolation check found (<see cref="Isolation"/>). <see cref="Failure"/> is set when not even one process
/// could be measured; the layout is then one process (<c>1 × 1</c>).
/// </summary>
public sealed record CalibrationOutcome(WorkerLayout Layout, float Speedup, int AgentsPerCopy, IReadOnlyList<CalibrationTrial> Trials,
    int? CappedAtWorkers, float UncappedSpeedup, IsolationVerdict Isolation, DateTimeOffset CalibratedAt, string? Failure = null)
{
    public bool Succeeded => Failure is null;
    /// <summary>With the cap: the workers of the layout the cap stopped (the one <see cref="UncappedSpeedup"/> was measured with).</summary>
    public int? NextWorkers { get; init; }

    /// <summary>The copies of one worker reach each other, so the layout keeps one copy per worker.</summary>
    public bool CopiesLeak => Isolation.Leaks;

    /// <summary>
    /// Tells the user what the calibration could not do: <see cref="CalibratingLayoutSource.CalibrationFailed"/> when it
    /// failed, <see cref="CalibratingLayoutSource.TrialFailed"/> once for the trials that failed (each layout with its
    /// reason), <see cref="CopyIsolation.CopiesLeak"/> when copies leak (which ones, and how to keep them apart),
    /// <see cref="CopyIsolation.Inconclusive"/> when the isolation check could not tell. <paramref name="where"/> is the
    /// diagnostics path (the <c>RLMultiProcess</c> node). A cached outcome reports the same as when it was measured.
    /// </summary>
    public void Report(DiagnosticList diagnostics, string where)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (Failure is not null)
        {
            diagnostics.Warn(CalibratingLayoutSource.CalibrationFailed, where, $"Calibration failed: {Failure}. Auto uses one worker with one copy.");
            return;
        }
        if (FailedTrials() is { } failed)
            diagnostics.Info(CalibratingLayoutSource.TrialFailed, where, $"Calibration could not measure {failed}, so it skipped that layout and chose {Layout}.");
        if (Isolation.State == IsolationState.Leaks)
            diagnostics.Warn(CopyIsolation.CopiesLeak, where, $"The game copies of one worker reach each other: {Isolation.Reason}. Auto uses one copy per worker ({Layout}).");
        else if (Isolation.State == IsolationState.Inconclusive)
            diagnostics.Info(CopyIsolation.Inconclusive, where, $"Calibration could not check that the game copies of one worker stay apart: {Isolation.Reason}. It kept {Layout}.");
    }

    /// <summary>
    /// Shows the outcome in the run's workers section: when it was measured, its speed-up, the cap and the isolation
    /// verdict. The layout itself is the learner's to show, once it begins with it (<c>Learner.Begin</c>).
    /// </summary>
    public void ApplyTo(LearnerStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        status.CalibratedAt = CalibratedAt;
        status.Speedup = Speedup;
        status.CappedAtWorkers = CappedAtWorkers;
        status.UncappedSpeedup = CappedAtWorkers is null ? 0f : UncappedSpeedup;
        status.NextWorkers = CappedAtWorkers is null ? null : NextWorkers;
        status.Isolation = Isolation;
        status.Calibration = null;
    }

    /// <summary>"8 × 1 (trial worker 3 exited …)" for each failed trial, joined; null when none failed.</summary>
    string? FailedTrials()
    {
        List<string>? failed = null;
        foreach (var trial in Trials)
            if (trial.Failure is { } reason) (failed ??= new()).Add($"{trial.Layout} ({reason})");
        return failed is null ? null : string.Join("; ", failed);
    }
}
