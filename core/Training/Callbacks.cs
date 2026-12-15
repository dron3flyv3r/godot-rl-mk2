using System;
using System.Collections;
using System.Collections.Generic;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>Where a single-answer contract must have one answer.</summary>
public enum ExclusiveScope : byte { Behavior, Scene }

/// <summary>Marks a single-answer interface: two callbacks or modules answering it is a diagnostic.</summary>
[AttributeUsage(AttributeTargets.Interface)]
public sealed class ExclusiveAttribute(string what, ExclusiveScope scope = ExclusiveScope.Behavior) : Attribute
{
    public string What { get; } = what;
    public ExclusiveScope Scope { get; } = scope;
}

/// <summary>A hook into a session. Override only the hooks you need; others cost nothing.</summary>
public abstract class TrainingCallback
{
    public virtual void OnTrainingStarted(TrainingContext ctx) { }
    /// <summary>The place to change knobs.</summary>
    public virtual void BeforeUpdate(TrainingContext ctx) { }
    public virtual void AfterUpdate(in UpdateInfo update, TrainingContext ctx) { }
    public virtual void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) { }
    public virtual void OnMetrics(MetricFrame frame, TrainingContext ctx) { }
    public virtual void OnProgress(in ProgressReading progress, TrainingContext ctx) { }
    public virtual void OnStageChanged(StageRef stage, TrainingContext ctx) { }
    /// <summary>After a checkpoint file was written (the Academy writes its run state beside it).</summary>
    public virtual void OnCheckpoint(int update, string path, TrainingContext ctx) { }
    /// <summary>About once a second of wall time, never during an update.</summary>
    public virtual void OnPoll(TrainingContext ctx) { }
    public virtual void OnFinished(FinishReason why, TrainingContext ctx) { }
}

/// <summary>Callbacks in order, one array per overridden hook; checks exclusive contracts once.</summary>
public sealed class CallbackList : IEnumerable<TrainingCallback>
{
    public static readonly DiagnosticCode ExclusiveConflict = new("training.exclusive_conflict");

    public CallbackList(ErrorPolicy policy, DiagnosticList? collected = null)
    {
        Policy = policy;
        Collected = collected ?? new DiagnosticList();
    }

    public ErrorPolicy Policy { get; }
    public DiagnosticList Collected { get; }
    readonly List<(TrainingCallback Callback, string Label)> _items = new();

    /// <summary>Label: "StopAtReward (RLStopAtReward)"; defaults to the type name.</summary>
    public void Add(TrainingCallback callback, string? label = null) => _items.Add((callback, label ?? callback.GetType().Name));
    public void Check(DiagnosticList diagnostics) => throw new NotImplementedException();

    public IEnumerator<TrainingCallback> GetEnumerator()
    {
        foreach (var item in _items) yield return item.Callback;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>One per session, reused across calls; reads through to the session.</summary>
public sealed class TrainingContext
{
    internal TrainingContext(TrainingSession session) => throw new NotImplementedException();

    public string Behavior => throw new NotImplementedException();
    public TrainingClock Clock => throw new NotImplementedException();
    public long StepBudget => throw new NotImplementedException();
    public TimeSpan Elapsed => throw new NotImplementedException();
    public bool IsPreflight => throw new NotImplementedException();
    public StageRef Stage => throw new NotImplementedException();
    public int StageCount => throw new NotImplementedException();
    /// <summary>No curriculum, or no stages: always true.</summary>
    public bool IsInFinalStage(StageRef stage) => throw new NotImplementedException();
    /// <summary>The current stage's recent episodes.</summary>
    public EpisodeWindow Episodes => throw new NotImplementedException();
    public ProgressReading? LastProgress => throw new NotImplementedException();
    public TrainedPolicy Policy => throw new NotImplementedException();
    public KnobControl<T> Knob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public KnobControl<T>? TryKnob<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public LossGroup? TryLossGroup(LossGroupKey key) => throw new NotImplementedException();
    /// <summary>Module traffic across processes (<see cref="SessionOptions.Messages"/>; a local router in one process).</summary>
    public ModuleRouter Messages => throw new NotImplementedException();
    /// <summary>The run folder; null when the session writes nothing (an outside logger writes next to the run here).</summary>
    public Session.RunFolder? Folder => throw new NotImplementedException();
    public void Record(Metric metric, float value) => throw new NotImplementedException();
    /// <summary>Ends the run; <c>By</c> is the calling callback's label.</summary>
    public void Finish(FinishKind kind, string detail = "") => throw new NotImplementedException();
    public void RequestCheckpoint() => throw new NotImplementedException();
}
