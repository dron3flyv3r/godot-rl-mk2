using System;
using GodotRL.Actions;
using GodotRL.Observations;

namespace GodotRL.Training;

/// <summary>A batch of environments stepped together, Godot-free (tests, headless research).</summary>
public interface IVectorEnv
{
    int Count { get; }
    ObservationSpec Observation { get; }
    ActionSpec Actions { get; }
    void Reset(long seed, Span<float> observations);
    /// <summary>
    /// Steps every env; an env whose episode ended resets itself and writes the new episode's first observation.
    /// <paramref name="finalObservations"/> gets the last observation of every ended episode (terminated or
    /// truncated), at the env's row.
    /// </summary>
    void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
              Span<StepOutcome> outcomes, Span<float> finalObservations);
    void WriteMasks(Span<byte> masks) => masks.Fill(1);
    /// <summary>
    /// Task parameters per episode (a curriculum). Called once before the first <see cref="Reset"/> when the session
    /// has a curriculum; the env calls <see cref="EpisodeParams.Draw"/> at each of its resets, before it writes the
    /// episode's first observation. Default: ignored (the env has no parameters).
    /// </summary>
    void UseParams(EpisodeParams parameters) { }
    /// <summary>Adds result and sources to an ended episode (the loop adds the draw's stage and table version).</summary>
    EpisodeSummary Annotate(int env, in EpisodeSummary episode) => episode;
    /// <summary>
    /// After each <see cref="Step"/>: the game metrics recorded during it (what <c>RL.record</c> is in a scene), each
    /// under its env. The loop gives them to the session tagged with the table version of the draw that env played.
    /// Default: none.
    /// </summary>
    void TakeMetrics(EnvMetrics into) { }
}
