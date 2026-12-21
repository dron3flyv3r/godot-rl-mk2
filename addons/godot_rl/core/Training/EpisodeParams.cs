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
    readonly CurriculumDriver _driver;
    readonly ParamDraw[] _current;

    public EpisodeParams(CurriculumDriver driver, int envs)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentOutOfRangeException.ThrowIfNegative(envs);
        _driver = driver;
        _current = new ParamDraw[envs];
        Array.Fill(_current, ParamDraw.None);
    }

    /// <summary>The parameter fields; <c>Fields.Size</c> floats per draw.</summary>
    public FieldSchema Fields => _driver.Fields;

    /// <summary>The next episode of <paramref name="env"/>: values in field order into <paramref name="values"/>.</summary>
    public ParamDraw Draw(int env, Span<float> values) => _current[env] = _driver.Draw(values);

    /// <summary>The draw <paramref name="env"/>'s running episode plays; <see cref="ParamDraw.None"/> before its first draw.</summary>
    public ParamDraw Current(int env) => _current[env];
}
