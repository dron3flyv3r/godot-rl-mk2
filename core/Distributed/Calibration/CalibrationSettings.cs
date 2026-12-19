using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Testing;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// How a calibration measures: the trial's time, the machine, the budget, the numbers the node fixed (held in every
/// trial) and where trial workers meet the learner. The part a trial worker needs travels to it as <see cref="Terms"/>.
/// The defaults keep a whole calibration to about 20–30 s on a many-core machine: short trials (a warm-up, then a short
/// measuring time) and an isolation probe only in the trials that need one (<see cref="IsolationJudge.Probes"/>).
/// </summary>
public sealed record CalibrationSettings
{
    /// <summary>The machine's logical cores; the search stops at one fewer workers (the learner needs one).</summary>
    public int Cores { get; init; } = Environment.ProcessorCount;
    /// <summary>The copies search's default ceiling.</summary>
    public const int DefaultMaxCopiesPerWorker = 16;

    /// <summary>The most game copies one worker runs; 1 skips the copies search (a scene without an <c>RLArenaCopies</c>).</summary>
    public int MaxCopiesPerWorker { get; init; } = DefaultMaxCopiesPerWorker;
    /// <summary>A layout is kept when it is at least this much faster than the best so far (0.05 = 5%).</summary>
    public float MinGain { get; init; } = 0.05f;
    public CalibrationBudget Budget { get; init; } = CalibrationBudget.Unbounded;
    /// <summary>Time a trial's workers take steps before they are measured (the policy and the physics warm up).</summary>
    public TimeSpan Warmup { get; init; } = TimeSpan.FromSeconds(0.5);
    /// <summary>Time a trial's workers are measured for.</summary>
    public TimeSpan Measure { get; init; } = TimeSpan.FromSeconds(1);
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
    /// <summary>Physics ticks a trial worker's isolation probe runs (<see cref="ICopyProbe"/>) before the trial measures; 0 runs none.</summary>
    public int IsolationTicks { get; init; } = 120;
    /// <summary>
    /// The longest a trial worker's isolation probe runs, from its welcome; a slower one is stopped, its trace is incomplete
    /// and the verdict inconclusive.
    /// </summary>
    public TimeSpan IsolationTime { get; init; } = TimeSpan.FromSeconds(3);
    /// <summary>How far two copy traces may differ and still count as the same (float noise).</summary>
    public Tolerance IsolationTolerance { get; init; } = new(1e-5f, 1e-4f);

    /// <summary>Workers the node fixed while copies are left to calibration: every trial runs this many; null searches them.</summary>
    public int? FixedWorkers { get; init; }
    /// <summary>Copies the node fixed while workers are left to calibration: every trial runs this many; null searches them.</summary>
    public int? FixedCopies { get; init; }

    /// <summary>The most workers a layout may have.</summary>
    public int MaxWorkers => FixedWorkers ?? Math.Max(1, Cores - 1);

    /// <summary>The first layout a search measures: one worker with one copy, or the fixed numbers.</summary>
    public WorkerLayout First => new(FixedWorkers ?? 1, FixedCopies ?? 1);

    /// <summary>
    /// Whether the copy-isolation check runs: only when the search picks the copies (copies set by hand, or a scene that has
    /// no copies, leave nothing for it to decide).
    /// </summary>
    public bool ChecksIsolation => FixedCopies is null && MaxCopiesPerWorker > 1;

    /// <summary>What a trial worker measures by, for its <see cref="WorkerArgs.Trial"/>.</summary>
    public TrialTerms Terms => new(Warmup, Measure, IsolationTicks, IsolationTime, HeartbeatInterval, HeartbeatTimeout);

    /// <summary>These settings measuring by <paramref name="terms"/> (a trial worker's, from the learner).</summary>
    public CalibrationSettings With(TrialTerms terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        return this with
        {
            Warmup = terms.Warmup,
            Measure = terms.Measure,
            IsolationTicks = terms.IsolationTicks,
            IsolationTime = terms.IsolationTime,
            HeartbeatInterval = terms.HeartbeatInterval,
            HeartbeatTimeout = terms.HeartbeatTimeout,
        };
    }

    /// <summary>The settings of a trial worker started with <paramref name="args"/>: the learner's terms, or the defaults without them.</summary>
    public static CalibrationSettings ForTrial(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var defaults = new CalibrationSettings();
        return args.Trial is { } terms ? defaults.With(terms) : defaults;
    }

    /// <summary>The numbers held in every trial, which a cached layout must have been measured with.</summary>
    public FixedNumbers Fixed => new(FixedWorkers, FixedCopies);
}
