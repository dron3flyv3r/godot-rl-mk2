using System;
using GodotRL.Data;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Sync;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed;

/// <summary>
/// How a <see cref="Learner"/> runs: where it listens, its token and build id, the layout, the workers' launcher, the sync
/// strategy per behavior, and how lost workers are handled. The node <c>RLMultiProcess</c> fills it from its settings;
/// code may build one directly.
/// </summary>
public sealed record LearnerOptions
{
    /// <summary>Where to listen; the transport's form (<c>127.0.0.1:0</c> for TCP, a name for loopback).</summary>
    public required string Endpoint { get; init; }
    /// <summary>The run's secret; a <c>Hello</c> without it is refused.</summary>
    public required string Token { get; init; }
    /// <summary>Protocol, plugin version, game assembly and behavior signatures; a worker with another is refused.</summary>
    public required string BuildId { get; init; }
    /// <summary>
    /// The layout, when it is known before the run (set by hand). Null: it is found later (calibration), and
    /// <see cref="Learner.Begin"/> gives it before workers start.
    /// </summary>
    public WorkerLayout? Layout { get; init; }
    /// <summary>The scene the workers run (<c>res://</c> path); part of a calibrated layout's key.</summary>
    public string Scene { get; init; } = "";
    /// <summary>Starts the workers; null when they are started some other way (tests, a cluster that joins by itself).</summary>
    public IWorkerLauncher? Launcher { get; init; }
    /// <summary>The scene's sensors read rendered pixels: every worker is started rendering (<see cref="WorkerArgs.NeedsRendering"/>).</summary>
    public bool NeedsRendering { get; init; }
    /// <summary>
    /// The strategy for a behavior whose store learns this way; null: the built-in for the mode. Its workers must choose
    /// alike (<see cref="WorkerClient.Sync"/>): a worker whose strategy has other terms is refused.
    /// </summary>
    public Func<LearningMode, SyncStrategy>? Sync { get; init; }
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>How long a started worker may take to say <c>Hello</c> (a cold Godot start imports first) before it is lost.</summary>
    public TimeSpan JoinTimeout { get; init; } = TimeSpan.FromMinutes(2);
    /// <summary>How long a worker may wait for a behavior the learner does not train before it is refused: the learner's own scene may still add it.</summary>
    public TimeSpan UnknownBehaviorTimeout { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>The clock heartbeats and timeouts read; tests pass a fake one.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;
    /// <summary>Respawns per worker before it is given up.</summary>
    public int Restarts { get; init; } = 3;
    public int MaxFrameBytes { get; init; } = WireProtocol.MaxFrameBytes;
    public string RunId { get; init; } = "";
    public long Seed { get; init; }
}
