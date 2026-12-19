using System;
using System.Collections.Generic;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Sync;

namespace GodotRL.Distributed.Status;

/// <summary>
/// What a multi-process run reports about its workers, kept current by the learner and the calibration (set in place,
/// no allocation per tick) and written by <see cref="RunWorkers"/> into run.json and the live status.
/// </summary>
public sealed class LearnerStatus
{
    public WorkerLayout? Layout { get; set; }
    public LayoutOrigin Origin { get; set; }
    public DateTimeOffset? CalibratedAt { get; set; }
    /// <summary>The layout's speed against one process, from calibration; 0 when unknown.</summary>
    public float Speedup { get; set; }
    public int Agents { get; set; }
    /// <summary>Auto stopped at this many workers because more agents would raise the update size past Steps per update.</summary>
    public int? CappedAtWorkers { get; set; }
    /// <summary>With the cap: the speed-up the next layout up would have given.</summary>
    public float UncappedSpeedup { get; set; }
    /// <summary>With the cap: the workers of that next layout up ("4 workers would run 1.8× faster").</summary>
    public int? NextWorkers { get; set; }
    /// <summary>What the copy-isolation check found for the calibrated layout; unchecked for a layout set by hand.</summary>
    public IsolationVerdict Isolation { get; set; } = IsolationVerdict.Unchecked;

    public SyncKind Sync { get; set; }
    public int MaxPolicyLag { get; set; }
    public int Round { get; set; }
    public int FragmentsIn { get; set; }
    public int FragmentsExpected { get; set; }
    public int Version { get; set; }
    public bool Updating { get; set; }
    /// <summary>While an update runs: how long it has taken so far; null otherwise.</summary>
    public double? UpdateSeconds { get; set; }
    public bool PreviewPaused { get; set; }
    public long DroppedFragments { get; set; }
    public bool Reproducible { get; set; } = true;
    public string? NotReproducibleReason { get; set; }

    public List<WorkerState> Workers { get; } = new();
    /// <summary>Set while calibrating; null otherwise.</summary>
    public CalibrationStatus? Calibration { get; set; }
}
