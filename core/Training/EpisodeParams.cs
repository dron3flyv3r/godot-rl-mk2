using System;
using GodotRL.Curriculum;
using GodotRL.Fields;

namespace GodotRL.Training;

/// <summary>
/// One run's per-episode task parameters for a batch of environments: a curriculum driver seen per env. The
/// <see cref="TrainingLoop"/> makes one when its session has a curriculum and hands it to
/// <see cref="IVectorEnv.UseParams"/>; the env draws at each of its resets, and the loop tags every ended episode
/// with the stage and table version of the draw it played.
/// </summary>
public sealed class EpisodeParams
{
    public EpisodeParams(CurriculumDriver driver, int envs) => throw new NotImplementedException();

    /// <summary>The parameter fields; <c>Fields.Size</c> floats per draw.</summary>
    public FieldSchema Fields => throw new NotImplementedException();
    /// <summary>The next episode of <paramref name="env"/>: values in field order into <paramref name="values"/>.</summary>
    public ParamDraw Draw(int env, Span<float> values) => throw new NotImplementedException();
    /// <summary>The draw <paramref name="env"/>'s running episode plays; <see cref="ParamDraw.None"/> before its first draw.</summary>
    public ParamDraw Current(int env) => throw new NotImplementedException();
}
