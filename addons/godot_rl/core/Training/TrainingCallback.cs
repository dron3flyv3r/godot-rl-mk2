using System.Collections.Generic;
using GodotRL.Curriculum;

namespace GodotRL.Training;

/// <summary>A hook into a session. Override only the hooks you need; others cost nothing.</summary>
public abstract class TrainingCallback
{
    /// <summary>What the run's record calls this callback when it is added without a label (<c>Finish.By</c>): its type's name unless overridden.</summary>
    public virtual string Label => GetType().Name;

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
    /// <summary>
    /// Before the session writes a model file (the run's model, a best model, a stage's completion model, the final
    /// one): add header metadata keys (a curriculum writes its lesson). Starts empty for every file.
    /// </summary>
    public virtual void OnExport(IDictionary<string, string> metadata, TrainingContext ctx) { }
    public virtual void OnFinished(FinishReason why, TrainingContext ctx) { }
}
