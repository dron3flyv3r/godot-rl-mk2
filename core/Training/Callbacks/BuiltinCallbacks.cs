using System;
using GodotRL.Config;
using GodotRL.Keys;

namespace GodotRL.Training.Callbacks;

/// <summary>Finishes with <see cref="FinishKind.StopCondition"/> once progress reaches the target (final stage only, by default).</summary>
public sealed class StopAtReward(float target, bool anyStage = false) : TrainingCallback
{
    public float Target { get; } = target;
    public bool AnyStage { get; } = anyStage;
    public override void OnProgress(in ProgressReading progress, TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>Finishes once the run's wall time passes the limit.</summary>
public sealed class StopAfterTime(double minutes) : TrainingCallback
{
    public double Minutes { get; } = minutes;
    public override void OnPoll(TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>Requests a checkpoint every n updates.</summary>
public sealed class CheckpointEvery(int updates) : TrainingCallback
{
    public int Updates { get; } = updates;
    public override void AfterUpdate(in UpdateInfo update, TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>Sets a knob from a schedule at the session's clock.</summary>
public sealed class AnnealKnob<T>(Knob<T> knob, Schedule schedule) : TrainingCallback where T : unmanaged, IComparable<T>
{
    public Knob<T> Knob { get; } = knob;
    public Schedule Schedule { get; } = schedule;
    public override void OnTrainingStarted(TrainingContext ctx) => throw new NotImplementedException();
    public override void BeforeUpdate(TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>The one-line update log on <see cref="Diagnostics.RLLog"/>.</summary>
public sealed class ConsoleProgress(int everyUpdates = 1) : TrainingCallback
{
    public int EveryUpdates { get; } = everyUpdates;
    public override void OnMetrics(MetricFrame frame, TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>
/// Writes each update's metric frame as long-format CSV rows <c>step,metric,value</c>, so metrics that start
/// later (evaluation, curriculum, <c>param/…</c>) are never dropped or misaligned.
/// </summary>
public sealed class CsvMetrics(string path) : TrainingCallback
{
    public string Path { get; } = path;
    public override void OnMetrics(MetricFrame frame, TrainingContext ctx) => throw new NotImplementedException();
    public override void OnFinished(FinishReason why, TrainingContext ctx) => throw new NotImplementedException();
}
