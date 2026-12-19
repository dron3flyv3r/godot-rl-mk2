using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Launch;

namespace GodotRL;

/// <summary>
/// What one <see cref="RLAcademyModule.CreateRoute"/> call gets: the run's diagnostics, the launch mode's id, whether the
/// launch is a scene check, the scene, what the launch asks of the layout for this run only (the Train menu's Workers
/// pick), and, when this process was launched as a worker or a calibration trial, its <see cref="WorkerArgs"/>. A module
/// that answers decides the process's role from it.
/// </summary>
public sealed class RouteSetup
{
    public static readonly DiagnosticCode BadWorkerArgs = new("launch.bad_worker_args", Severity.Error,
        "The process was started as a worker, but its worker arguments cannot be read, so it cannot join the learner.",
        "Workers are started by the learner (RLMultiProcess); start training from the Train menu rather than by hand.");

    internal RouteSetup(DiagnosticList diagnostics, string launchMode, bool isCheck, string scene, string? workerArgs,
        int? workers = null, bool recalibrate = false)
    {
        Diagnostics = diagnostics;
        LaunchMode = launchMode;
        IsCheck = isCheck;
        Scene = scene;
        Workers = workers;
        Recalibrate = recalibrate;
        if (string.IsNullOrEmpty(workerArgs)) return;
        try
        {
            Worker = WorkerArgsCodec.Decode(workerArgs);
        }
        catch (FormatException e)
        {
            diagnostics.Error(BadWorkerArgs, "", e.Message);
        }
    }

    public DiagnosticList Diagnostics { get; }
    /// <summary>The launch mode's id (<c>train</c>, <c>worker</c>, a project's own).</summary>
    public string LaunchMode { get; }
    public bool IsCheck { get; }
    public string Scene { get; }
    /// <summary>
    /// The worker processes this launch asks for over the node's own setting: 0 for one process (no workers), a number for
    /// that many; null keeps the node's.
    /// </summary>
    public int? Workers { get; }
    /// <summary>The launch asks to measure the layout again before the run, whatever is cached.</summary>
    public bool Recalibrate { get; }
    /// <summary>Set when this process was launched to join a learner; null otherwise (or when its arguments were bad).</summary>
    public WorkerArgs? Worker { get; }
}
