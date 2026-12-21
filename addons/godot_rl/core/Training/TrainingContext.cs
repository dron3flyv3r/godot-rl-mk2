using System;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>One per session, reused across calls; reads through to the session.</summary>
public sealed class TrainingContext
{
    readonly TrainingSession _session;
    ModuleRouter? _localMessages;
    CallbackList.Entry? _current;

    internal TrainingContext(TrainingSession session) => _session = session;

    public string Behavior => _session.Behavior;
    public TrainingClock Clock => _session.Clock;
    /// <summary>The run's step budget; <see cref="long.MaxValue"/> when it has none.</summary>
    public long StepBudget => _session.Options.TotalSteps ?? long.MaxValue;
    public TimeSpan Elapsed => _session.Elapsed;
    public bool IsPreflight => _session.IsPreflight;
    public StageRef Stage => _session.Options.Curriculum?.Stage ?? StageRef.None;
    public int StageCount => _session.Options.Curriculum?.StageCount ?? 0;
    /// <summary>Where the current lesson's goal stands; null without a curriculum.</summary>
    public GoalProgress? LessonGoal => _session.Options.Curriculum?.Goal;
    /// <summary>No curriculum, or no stages: always true.</summary>
    public bool IsInFinalStage(StageRef stage) =>
        _session.Options.Curriculum is not { StageCount: > 0 } driver || driver.IsFinalStage(stage);
    /// <summary>The current stage's recent episodes.</summary>
    public EpisodeWindow Episodes => _session.ProgressWindow;
    public ProgressReading? LastProgress => _session.LastProgress;
    /// <summary>The reading the kept best model was saved at (the session's ranking decides); null before one.</summary>
    public ProgressReading? BestProgress => _session.BestProgress;
    public TrainedPolicy Policy => _session.Policy;

    public KnobControl<T> Knob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> =>
        TryKnob(knob) ?? throw DiagnosticException.Of(KnobSet.NotOffered, knob.Name,
            $"{_session.Trainer?.GetType().Name ?? "The trainer"} offers no knob '{knob.Name}'.");

    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => _session.Trainer?.TryKnob(knob);
    public LossGroup? TryLossGroup(LossGroupKey key) => _session.Trainer?.TryLossGroup(key);
    /// <summary>A capability of the session's trainer (<see cref="ITrainer.Get{T}"/>); null when it has none.</summary>
    public T? Get<T>() where T : class => _session.Trainer?.Get<T>();
    /// <summary>Module traffic across processes (<see cref="SessionOptions.Messages"/>; a local router in one process).</summary>
    public ModuleRouter Messages => _session.Options.Messages ?? (_localMessages ??= new ModuleRouter(ProcessRole.Local));
    /// <summary>The run folder; null when the session writes nothing (an outside logger writes next to the run here).</summary>
    public Session.RunFolder? Folder => IsPreflight ? null : _session.Options.Folder;
    /// <summary>A metric for the next update's frame (no table version: it never feeds a curriculum).</summary>
    public void Record(Metric metric, float value) => _session.Record(metric, value, TableVersion.None);
    /// <summary>Ends the run; <c>By</c> is the calling callback's label.</summary>
    public void Finish(FinishKind kind, string detail = "") =>
        _session.RequestFinish(new FinishReason(kind, detail, _current?.Label, _current?.Callback.GetType().Name));
    /// <summary>As <see cref="Finish(FinishKind, string)"/>, with <c>ByType</c> naming what the callback acts for (a stop condition).</summary>
    internal void Finish(FinishKind kind, string detail, string byType) =>
        _session.RequestFinish(new FinishReason(kind, detail, _current?.Label, byType));
    public void RequestCheckpoint() => _session.RequestCheckpoint();

    internal bool IsLive => _session.IsActive;
    internal ErrorPolicy Errors => IsPreflight ? ErrorPolicy.Collect : _session.Callbacks.Policy;
    internal void Enter(CallbackList.Entry entry) => _current = entry;
    internal void Leave() => _current = null;

    internal void FailedBy(CallbackList.Entry entry, Diagnostic problem) =>
        _session.Finish(new FinishReason(FinishKind.Failed, problem.ToString(), entry.Label, entry.Callback.GetType().Name));
}
