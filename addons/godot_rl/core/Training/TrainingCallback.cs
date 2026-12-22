using System.Collections.Generic;
using GodotRL.Curriculum;

namespace GodotRL.Training;

/// <summary>Runs your code during training. Override only the methods you need.</summary>
public abstract class TrainingCallback
{
    /// <summary>
    /// The name the run's record uses when this callback ends the run.
    /// <para><c>Finish.By</c>: the type's name unless overridden or a label is given when it is added.</para>
    /// </summary>
    public virtual string Label => GetType().Name;

    /// <summary>Once, when the run starts.</summary>
    public virtual void OnTrainingStarted(TrainingContext ctx) { }
    /// <summary>Before each update; the place to change a training setting.</summary>
    public virtual void BeforeUpdate(TrainingContext ctx) { }
    /// <summary>After each update, with its counts and metrics.</summary>
    public virtual void AfterUpdate(in UpdateInfo update, TrainingContext ctx) { }
    /// <summary>For each finished episode.</summary>
    public virtual void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) { }
    /// <summary>With the numbers of each update.</summary>
    public virtual void OnMetrics(MetricFrame frame, TrainingContext ctx) { }
    /// <summary>When a new progress reward is read.</summary>
    public virtual void OnProgress(in ProgressReading progress, TrainingContext ctx) { }
    /// <summary>When a curriculum moves to another lesson.</summary>
    public virtual void OnStageChanged(StageRef stage, TrainingContext ctx) { }
    /// <summary>
    /// After a checkpoint file was written.
    /// <para>After a checkpoint file was written (the Academy writes its run state beside it).</para>
    /// </summary>
    public virtual void OnCheckpoint(int update, string path, TrainingContext ctx) { }
    /// <summary>About once a second of real time, never during an update.</summary>
    public virtual void OnPoll(TrainingContext ctx) { }
    /// <summary>
    /// Before a model file is written: add your own entries to its header.
    /// <para>Starts empty for every file: the run's model, a best model, a lesson's model, the final one.</para>
    /// </summary>
    public virtual void OnExport(IDictionary<string, string> metadata, TrainingContext ctx) { }
    /// <summary>Once, with the reason the run ended.</summary>
    public virtual void OnFinished(FinishReason why, TrainingContext ctx) { }
}
