namespace GodotRL.Curriculum;

/// <summary>
/// A distribution that moves with the steps of the stage that sets it (a ramp). The lesson controller asks it for
/// its distribution <see cref="At"/> the stage's steps; later stages, revisits and a played stage get it at its end.
/// A stage's goal counts only once every one of its ramps reached its end.
/// </summary>
public interface IStageRamp
{
    /// <summary>Steps of its stage until it reaches its end.</summary>
    long Steps { get; }
    /// <summary>What to draw after <paramref name="stepsInStage"/> steps of its stage (at or past <see cref="Steps"/>: its end).</summary>
    ParamDistribution At(long stepsInStage);
}
