using GodotRL.Curriculum;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>A progress reading: the reward the run is judged by, and the stage it came from.</summary>
public readonly record struct ProgressReading(float Reward, StageRef Stage, bool FromEvaluation)
{
    /// <summary>How strong the policy is against its opponents; null in a run that is not rated. A rated run is judged by this, not by the reward.</summary>
    public float? Rating { get; init; }

    internal void Save(StateWriter w)
    {
        w.Floats("reward", [Reward]);
        w.Ints("stage", [Stage.Index, FromEvaluation ? 1 : 0]);
        if (Rating is { } rating) w.Floats("rating", [rating]);
    }

    internal static ProgressReading Load(StateReader r)
    {
        var stage = r.Ints("stage");
        return new ProgressReading(r.Floats("reward")[0], new StageRef(stage[0]), stage[1] != 0)
        {
            Rating = r.Has("rating") ? r.Floats("rating")[0] : null,
        };
    }
}
