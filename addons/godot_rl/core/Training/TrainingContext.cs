using System;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// What a callback reads and changes: the run, its trainer and how to end it.
/// <para>One per session, reused across calls; reads through to the session.</para>
/// </summary>
public sealed class TrainingContext
{
    readonly TrainingSession _session;
    ModuleRouter? _localMessages;
    CallbackList.Entry? _current;

    internal TrainingContext(TrainingSession session) => _session = session;

    /// <summary>The name of the behavior this session trains.</summary>
    public string Behavior => _session.Behavior;
    /// <summary>Steps taken, the step budget and updates made.</summary>
    public TrainingClock Clock => _session.Clock;
    /// <summary>The run's step budget; <c>long.MaxValue</c> when it has none.</summary>
    public long StepBudget => _session.Options.TotalSteps ?? long.MaxValue;
    /// <summary>Real time since the run started.</summary>
    public TimeSpan Elapsed => _session.Elapsed;
    /// <summary>True in a scene check's short trial run; a callback that keeps state returns early then.</summary>
    public bool IsPreflight => _session.IsPreflight;
    /// <summary>The current lesson of the curriculum.</summary>
    public StageRef Stage => _session.Options.Curriculum?.Stage ?? StageRef.None;
    /// <summary>The number of lessons; 0 without a curriculum.</summary>
    public int StageCount => _session.Options.Curriculum?.StageCount ?? 0;
    /// <summary>Where the current lesson's goal stands; null without a curriculum.</summary>
    public GoalProgress? LessonGoal => _session.Options.Curriculum?.Goal;
    /// <summary>Whether <paramref name="stage"/> is the last lesson; always true without a curriculum.</summary>
    public bool IsInFinalStage(StageRef stage) =>
        _session.Options.Curriculum is not { StageCount: > 0 } driver || driver.IsFinalStage(stage);
    /// <summary>The recent episodes of the current lesson.</summary>
    public EpisodeWindow Episodes => _session.ProgressWindow;
    /// <summary>The newest progress reward; null before the first.</summary>
    public ProgressReading? LastProgress => _session.LastProgress;
    /// <summary>
    /// The reward the best model so far was saved at; null before one.
    /// <para>The reading the kept best model was saved at (the session's ranking decides); null before one.</para>
    /// </summary>
    public ProgressReading? BestProgress => _session.BestProgress;
    /// <summary>The policy being trained: snapshot or export it.</summary>
    public TrainedPolicy Policy => _session.Policy;

    /// <summary>A training setting to change while training; fails when the trainer does not offer it.</summary>
    public KnobControl<T> Knob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> =>
        TryKnob(knob) ?? throw DiagnosticException.Of(KnobSet.NotOffered, knob.Name,
            $"{_session.Trainer?.GetType().Name ?? "The trainer"} offers no knob '{knob.Name}'.");

    /// <summary>As <c>Knob</c>, but null when the trainer does not offer it.</summary>
    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => _session.Trainer?.TryKnob(knob);
    /// <summary>A group of the algorithm's loss terms, to add your own; null when there is none.</summary>
    public LossGroup? TryLossGroup(LossGroupKey key) => _session.Trainer?.TryLossGroup(key);
    /// <summary>Something else the trainer offers, by its type; null when it does not.</summary>
    public T? Get<T>() where T : class => _session.Trainer?.Get<T>();
    /// <summary>
    /// Sends and receives messages between processes.
    /// <para>Module traffic across processes (<see cref="SessionOptions.Messages"/>; a local router in one process).</para>
    /// </summary>
    public ModuleRouter Messages => _session.Options.Messages ?? (_localMessages ??= new ModuleRouter(ProcessRole.Local));
    /// <summary>
    /// The run folder; null when the run writes nothing.
    /// <para>The run folder; null when the session writes nothing (an outside logger writes next to the run here).</para>
    /// </summary>
    public Session.RunFolder? Folder => IsPreflight ? null : _session.Options.Folder;
    /// <summary>
    /// Adds a number to the next update's metrics.
    /// <para>A metric for the next update's frame (no table version: it never feeds a curriculum).</para>
    /// </summary>
    public void Record(Metric metric, float value) => _session.Record(metric, value, TableVersion.None);
    /// <summary>Ends the run; the record names your callback.</summary>
    public void Finish(FinishKind kind, string detail = "") =>
        _session.RequestFinish(new FinishReason(kind, detail, _current?.Label, _current?.Callback.GetType().Name));
    /// <summary>As <see cref="Finish(FinishKind, string)"/>, with <c>ByType</c> naming what the callback acts for (a stop condition).</summary>
    internal void Finish(FinishKind kind, string detail, string byType) =>
        _session.RequestFinish(new FinishReason(kind, detail, _current?.Label, byType));
    /// <summary>Writes a checkpoint after the current update.</summary>
    public void RequestCheckpoint() => _session.RequestCheckpoint();

    /// <summary>Writes the session's state to a checkpoint file of its own, beside those the run keeps.</summary>
    internal void WriteStateTo(string path, State.StateContents contents) => _session.WriteStateTo(path, contents);

    internal bool IsLive => _session.IsActive;
    internal ErrorPolicy Errors => IsPreflight ? ErrorPolicy.Collect : _session.Callbacks.Policy;
    internal void Enter(CallbackList.Entry entry) => _current = entry;
    internal void Leave() => _current = null;

    internal void FailedBy(CallbackList.Entry entry, Diagnostic problem) =>
        _session.Finish(new FinishReason(FinishKind.Failed, problem.ToString(), entry.Label, entry.Callback.GetType().Name));
}
