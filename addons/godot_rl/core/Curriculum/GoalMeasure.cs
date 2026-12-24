using GodotRL.Discovery;

namespace GodotRL.Curriculum;

/// <summary>What a lesson goal measures. Mirrored by <c>RLLessonGoal.RLMeasure</c>.</summary>
[GdMirror(LessonGoal.Script, Member = "RLMeasure")]
public enum GoalMeasure
{
    /// <summary>Share of the window's episodes that ended with <c>EpisodeResult.Success</c>.</summary>
    SuccessRate,
    /// <summary>Mean episode reward over the window.</summary>
    Reward,
    /// <summary>Mean episode length over the window.</summary>
    EpisodeLength,
    /// <summary>Steps in the stage (a schedule; no window).</summary>
    Steps,
    /// <summary>Mean of a game metric over the last <c>Window</c> updates that recorded it.</summary>
    Metric,
}
