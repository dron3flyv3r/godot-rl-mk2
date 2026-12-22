using System;
using GodotRL.Actions;
using GodotRL.Observations;

namespace GodotRL.Training;

/// <summary>Your game in plain C#: many copies stepped together. Training needs nothing else from a game.</summary>
public interface IVectorEnv
{
    /// <summary>How many copies of the game there are. Required.</summary>
    int Count { get; }
    /// <summary>What the policy sees. Required.</summary>
    ObservationSpec Observation { get; }
    /// <summary>What the policy picks. Required.</summary>
    ActionSpec Actions { get; }
    /// <summary>Starts a new episode in every copy and writes its first observation. Required.</summary>
    void Reset(long seed, Span<float> observations);
    /// <summary>
    /// Takes one action per copy and writes observation, reward and outcome. A copy whose episode ended starts the next by itself. Required.
    /// <para><paramref name="finalObservations"/> gets the last observation of every ended episode (terminated or truncated), at the env's row;
    /// <paramref name="observations"/> then holds the new episode's first.</para>
    /// </summary>
    void Step(ReadOnlySpan<float> actions, Span<float> observations, Span<float> rewards,
              Span<StepOutcome> outcomes, Span<float> finalObservations);
    /// <summary>Marks which choices each copy may pick now (0 is off). All are allowed unless implemented.</summary>
    void WriteMasks(Span<byte> masks) => masks.Fill(1);
    /// <summary>
    /// Receives a curriculum's parameters; call <c>Draw</c> at each reset. Ignored unless implemented.
    /// <para>Called once before the first <see cref="Reset"/> when the session has a curriculum; the env draws before it writes the episode's first observation.</para>
    /// </summary>
    void UseParams(EpisodeParams parameters) { }
    /// <summary>
    /// Adds how an episode went (success or failure) and its reward sources. Nothing is added unless implemented.
    /// <para>The loop adds the draw's stage and table version.</para>
    /// </summary>
    EpisodeSummary Annotate(int env, in EpisodeSummary episode) => episode;
    /// <summary>
    /// Hands over the game's own numbers after each step. None unless implemented.
    /// <para>What <c>RL.record</c> is in a scene, each under its env. The loop gives them to the session tagged with the table version of the draw that env played.</para>
    /// </summary>
    void TakeMetrics(EnvMetrics into) { }
}
