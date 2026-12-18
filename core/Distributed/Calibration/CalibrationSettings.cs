using System;
using GodotRL.Testing;

namespace GodotRL.Distributed.Calibration;

/// <summary>How a calibration measures: the trial's time, the machine, the budget and where trial workers meet the learner.</summary>
public sealed record CalibrationSettings
{
    /// <summary>The machine's logical cores; the search stops at one fewer workers (the learner needs one).</summary>
    public int Cores { get; init; } = Environment.ProcessorCount;
    /// <summary>The most game copies one worker runs; 1 skips the copies search (a scene without an <c>RLEnvReplicator</c>).</summary>
    public int MaxCopiesPerWorker { get; init; } = 16;
    /// <summary>A layout is kept when it is at least this much faster than the best so far (0.05 = 5%).</summary>
    public float MinGain { get; init; } = 0.05f;
    public CalibrationBudget Budget { get; init; } = CalibrationBudget.Unbounded;
    /// <summary>Time a trial's workers take steps before they are measured.</summary>
    public TimeSpan Warmup { get; init; } = TimeSpan.FromSeconds(1.5);
    /// <summary>Time a trial's workers are measured for.</summary>
    public TimeSpan Measure { get; init; } = TimeSpan.FromSeconds(4);
    /// <summary>How long every worker of a trial may take to start and say hello (a Godot process loads the scene first).</summary>
    public TimeSpan JoinTimeout { get; init; } = TimeSpan.FromSeconds(60);
    /// <summary>How long a trial may take to report after its measuring time is over.</summary>
    public TimeSpan ReportGrace { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>How long workers get to exit after <c>Stop</c> before they are killed.</summary>
    public TimeSpan ExitGrace { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>Where the trial listener binds (<c>127.0.0.1:0</c> for TCP).</summary>
    public string Endpoint { get; init; } = "127.0.0.1:0";
    /// <summary>Whether the scene's sensors need rendering (<c>WorkerArgs.NeedsRendering</c>).</summary>
    public bool NeedsRendering { get; init; }
    public long Seed { get; init; }
    /// <summary>Physics ticks a trial worker's isolation probe runs (<see cref="ICopyProbe"/>) before the trial measures.</summary>
    public int IsolationTicks { get; init; } = 120;
    /// <summary>The longest a trial worker waits for its isolation probe; a slower one is stopped and its trace is incomplete.</summary>
    public TimeSpan IsolationTime { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>How far two copy traces may differ and still count as the same (float noise).</summary>
    public Tolerance IsolationTolerance { get; init; } = new(1e-5f, 1e-4f);

    /// <summary>The most workers a layout may have.</summary>
    public int MaxWorkers => Math.Max(1, Cores - 1);
}
