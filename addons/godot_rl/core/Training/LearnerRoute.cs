using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Status;
using GodotRL.Distributed.Sync;
using GodotRL.Models;

namespace GodotRL.Training;

/// <summary>
/// A learner process: its sessions train only on its workers' steps (<see cref="Learner"/>), with updates in the
/// background so the main thread keeps polling. Its scene previews the newest weights (<see cref="SceneDrive.Preview"/>,
/// with a window) or is never ticked (<see cref="SceneDrive.Idle"/>, headless). Every session reports the
/// <see cref="RunWorkers"/> section. When the last session ends, the workers are told to stop.
/// <para>A learner without a layout (Auto) gets it here: once its sessions are built, each tick asks the layout source
/// for the layout of their behaviors (the key from their policy signatures, the budget from their update sizes; made
/// again when a session opens before the layout is known) until it answers, then begins the learner with it
/// (<see cref="Learner.Begin"/>, with the source's <see cref="ILayoutSource.Origin"/>), which starts the workers. The
/// sessions' clocks start again then, so the first update's speed and the elapsed time leave the calibration out.</para>
/// <para>The session's <c>BeforeUpdate</c> callbacks run on the main thread when an update starts, and its after-update
/// steps (<c>AfterUpdate</c>, metrics, files) at the poll that sees it ended; only <c>Trainer.Update</c> runs on the
/// update thread.</para>
/// </summary>
public sealed class LearnerRoute : IUpdateRoute, IDisposable
{
    readonly List<TrainingSession> _open = new();
    readonly List<TrainingSession> _closed = new();
    readonly ILayoutSource? _layouts;
    LayoutRequest? _request;

    /// <param name="layouts">Where the layout comes from when the learner was built without one; null when it has one.</param>
    public LearnerRoute(Learner learner, SceneDrive scene, ILayoutSource? layouts = null)
    {
        ArgumentNullException.ThrowIfNull(learner);
        if (scene == SceneDrive.Collect)
            throw new ArgumentException("A learner never collects steps of its own: its scene previews (Preview) or idles (Idle).", nameof(scene));
        if (!learner.HasLayout && layouts is null)
            throw new ArgumentException("A learner without a layout needs a layout source to get one.", nameof(layouts));
        Learner = learner;
        Scene = scene;
        _layouts = layouts;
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
        _request = null;
    }

    /// <summary>The learner polls once per tick: at the first active session's poll (after its layout is known).</summary>
    public void Poll(TrainingSession session)
    {
        foreach (var open in _open)
        {
            if (!open.IsActive) continue;
            if (ReferenceEquals(open, session) && (Learner.HasLayout || TryBegin())) Learner.Poll();
            return;
        }
    }

    /// <summary>
    /// A session that ends while others train ends its behavior on the workers. The last one stops the workers, by why it
    /// ended (and a calibration that still runs); then every ended
    /// session's run.json is written once more, so its workers section shows them stopped rather than mid-round.
    /// </summary>
    public void Close(TrainingSession session)
    {
        if (!_open.Remove(session)) return;
        _closed.Add(session);
        var finished = session.Finished;
        if (_open.Count > 0)
        {
            Learner.End(session, StopReasonOf(finished), finished?.Describe() ?? "");
            return;
        }
        (_layouts as IDisposable)?.Dispose();
        Learner.Stop(StopReasonOf(finished), finished?.Describe() ?? "");
        foreach (var ended in _closed) ended.RewriteRunJson();
    }

    public void Finishing(FinishReason reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Learner.Stop(StopReasonOf(reason), reason.Describe());
    }

    static StopReason StopReasonOf(FinishReason? finished) => finished?.Status switch
    {
        RunStatus.Stopped => StopReason.StoppedByUser,
        RunStatus.Failed => StopReason.Failed,
        _ => StopReason.Finished,
    };

    /// <summary>The handle the learner gave the session's behavior when it opened (<see cref="ILearnerBehaviorHost.Handle"/>).</summary>
    public BehaviorHandle? HandleOf(TrainingSession session) =>
        _open.Contains(session) ? new BehaviorHandle(Learner.Host(session).Handle) : null;

    public void Dispose()
    {
        (_layouts as IDisposable)?.Dispose();
        Learner.Dispose();
    }

    /// <summary>Asks the source for the open sessions' layout (the request is made again after a session opened); true once the learner began with it.</summary>
    bool TryBegin()
    {
        _request ??= RequestOf(_open, Learner.Options.Scene);
        if (_layouts!.Layout(_request.Value) is not { } layout) return false;
        Learner.Begin(layout, _layouts.Origin);
        foreach (var open in _open) open.RestartClocks();
        return true;
    }

    /// <summary>The layout key of the sessions' behaviors and the strictest of their update budgets.</summary>
    static LayoutRequest RequestOf(IReadOnlyList<TrainingSession> sessions, string scene)
    {
        var signatures = new List<PolicySignature>();
        var budgets = new List<CalibrationBudget>();
        foreach (var session in sessions)
        {
            if (session.Trainer is not { } trainer) continue;
            signatures.Add(trainer.Signature);
            if (trainer.Get<IUpdateSize>() is { } size)
                budgets.Add(new CalibrationBudget(size.StepsPerUpdate, size.MinStepsPerAgent, AllowLargerUpdates: false));
        }
        return new LayoutRequest(LayoutKeys.Of(scene, signatures), CalibrationBudget.Strictest(budgets));
    }
}
