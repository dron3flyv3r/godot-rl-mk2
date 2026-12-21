using GodotRL.Training;

namespace GodotRL.Distributed.Frames;

/// <summary>A worker session's callback that writes each ended episode into the reports of the next fragment.</summary>
internal sealed class EpisodeTap(SceneReports reports) : TrainingCallback
{
    public override string Label => "multiprocess";

    public override void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx) => reports.Add(episode);
}
