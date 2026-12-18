using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Status;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training;

/// <summary>
/// A learner process: its sessions train only on its workers' steps (<see cref="Learner"/>), with updates in the
/// background so the main thread keeps polling. Its scene previews the newest weights (<see cref="SceneDrive.Preview"/>,
/// with a window) or is never ticked (<see cref="SceneDrive.Idle"/>, headless). Every session reports the
/// <see cref="RunWorkers"/> section. When the last session ends, the workers are told to stop.
/// <para>The session's <c>BeforeUpdate</c> callbacks run on the main thread when an update starts, and its after-update
/// steps (<c>AfterUpdate</c>, metrics, files) at the poll that sees it ended; only <c>Trainer.Update</c> runs on the
/// update thread.</para>
/// </summary>
public sealed class LearnerRoute : IUpdateRoute, IDisposable
{
    readonly List<TrainingSession> _open = new();

    public LearnerRoute(Learner learner, SceneDrive scene)
    {
        ArgumentNullException.ThrowIfNull(learner);
        if (scene == SceneDrive.Collect)
            throw new ArgumentException("A learner never collects steps of its own: its scene previews (Preview) or idles (Idle).", nameof(scene));
        Learner = learner;
        Scene = scene;
    }

    public Learner Learner { get; }
    public ProcessRole Role => ProcessRole.Learner;
    public ModuleRouter Messages => Learner.Messages;
    public SyncedValues Synced => Learner.Synced;
    public SceneDrive Scene { get; }

    public IUpdateRunner CreateUpdateRunner() => new BackgroundUpdateRunner();

    public void Open(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Learner.Host(session);
        var problems = new DiagnosticList();
        session.Sections.Describe(new RunWorkers(Learner.Status), problems);
        foreach (var problem in problems.All) RLLog.Report(problem);
        _open.Add(session);
    }

    /// <summary>The learner polls once per tick: at the first active session's poll.</summary>
    public void Poll(TrainingSession session)
    {
        foreach (var open in _open)
        {
            if (!open.IsActive) continue;
            if (ReferenceEquals(open, session)) Learner.Poll();
            return;
        }
    }

    /// <summary>The last session to end stops the workers, by why it ended.</summary>
    public void Close(TrainingSession session)
    {
        if (!_open.Remove(session) || _open.Count > 0) return;
        var finished = session.Finished;
        var reason = finished?.Status switch
        {
            RunStatus.Stopped => StopReason.StoppedByUser,
            RunStatus.Failed => StopReason.Failed,
            _ => StopReason.Finished,
        };
        Learner.Stop(reason, finished?.Describe() ?? "");
    }

    /// <summary>The handle the learner gave the session's behavior when it opened (<see cref="ILearnerBehaviorHost.Handle"/>).</summary>
    public BehaviorHandle? HandleOf(TrainingSession session) =>
        _open.Contains(session) ? new BehaviorHandle(Learner.Host(session).Handle) : null;

    public void Dispose() => Learner.Dispose();
}
