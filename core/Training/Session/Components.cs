using System;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>
/// A run's folder layout: <c>model.rlmodel</c>, <c>best.rlmodel</c>, <c>best_stage_&lt;n&gt;.rlmodel</c>,
/// <c>stage_&lt;n&gt;_complete.rlmodel</c>, <c>metrics.bin</c>, <c>checkpoints/</c>, <c>run.json</c>. Atomic writes.
/// </summary>
public sealed class RunFolder
{
    public const string Model = "model.rlmodel";
    public const string Best = "best.rlmodel";
    public const string Metrics = "metrics.bin";
    public const string Checkpoints = "checkpoints";
    public const string RunJson = "run.json";
    /// <summary>Run-level state saved once per checkpoint, not per session (shared curriculum drivers, module state).</summary>
    public const string RunState = "checkpoints/run_state.rlckpt";

    RunFolder(string path) => Path = path;

    public string Path { get; }
    public static RunFolder Create(string path) => throw new NotImplementedException();
    public static RunFolder Resume(string path) => throw new NotImplementedException();
    public static string BestOfStage(int stage) => $"best_stage_{stage}.rlmodel";
    public static string StageComplete(int stage) => $"stage_{stage}_complete.rlmodel";
    public void WriteModel(string name, ModelFile model) => throw new NotImplementedException();
    public void WriteRunJson(RunStatus status, FinishReason? finish = null) => throw new NotImplementedException();
}

/// <summary>metrics.bin (<c>GDRLMET2</c>): a header per <see cref="Metric"/>, per-episode records, per-update frames.</summary>
public sealed class MetricsWriter(RunFolder folder) : TrainingCallback
{
    public static ReadOnlySpan<byte> Magic => "GDRLMET2"u8;
    public RunFolder Folder { get; } = folder;
    public override void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) => throw new NotImplementedException();
    public override void OnMetrics(MetricFrame frame, TrainingContext ctx) => throw new NotImplementedException();
}

/// <summary>Writes the session's state tree through <see cref="CheckpointFile"/>; prunes to a count; resumes.</summary>
public sealed class CheckpointWriter(RunFolder folder, StateTree state, int keep)
{
    public RunFolder Folder { get; } = folder;
    public StateTree State { get; } = state;
    public int Keep { get; } = keep;
    public string Write(int update, PolicySignature signature) => throw new NotImplementedException();
    public bool TryResume(PolicySignature signature, Diagnostics.DiagnosticList diagnostics) => throw new NotImplementedException();
}

/// <summary>Keeps the best model (and per-stage best) by an <see cref="IProgressRanking"/>.</summary>
public sealed class BestModelKeeper(RunFolder? folder, IProgressRanking ranking)
{
    public RunFolder? Folder { get; } = folder;
    public IProgressRanking Ranking { get; } = ranking;
    public ProgressReading? Best => throw new NotImplementedException();
    /// <summary>True when the reading is the new best (the model was written).</summary>
    public bool Offer(in ProgressReading reading, Func<ModelFile> export) => throw new NotImplementedException();
}

/// <summary>Reward, else stage then reward when there are stages.</summary>
public sealed class DefaultRanking(bool byStage) : IProgressRanking
{
    public bool ByStage { get; } = byStage;
    public bool IsBetter(in ProgressReading candidate, in ProgressReading best) =>
        ByStage && candidate.Stage.Index != best.Stage.Index
            ? candidate.Stage.Index > best.Stage.Index
            : candidate.Reward > best.Reward;
}

/// <summary>Collection clock (paused during updates) and steps per second.</summary>
public sealed class SpeedMeter
{
    public void Resume() => throw new NotImplementedException();
    public void Pause() => throw new NotImplementedException();
    public float Sample(long steps) => throw new NotImplementedException();
}
