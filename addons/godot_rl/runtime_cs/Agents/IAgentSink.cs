using System;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Where a claimed agent's steps go: decisions, closed steps, ended episodes and game metrics of one behavior (its
/// training session, <c>SessionSink</c>). Agent ids are the sink's own, handed out by the stepper when it claims an
/// agent (<see cref="AgentStepper.Claim"/>).
/// </summary>
internal interface IAgentSink
{
    /// <summary>The rows every agent of this sink reads and writes, from the layout its decider uses.</summary>
    AgentShape Shape { get; }
    /// <summary>A step of <paramref name="agent"/> closed; <paramref name="finalObservation"/> is empty for a continued step.</summary>
    void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation);
    /// <summary>The close phase is over: every step of this tick was handed to <see cref="StepClosed"/>.</summary>
    void ClosePhaseDone();
    /// <summary><c>Agent</c> is the sink's agent id.</summary>
    void EpisodeEnded(in EpisodeSummary episode);
    /// <summary>Writes an action row (agent units) for every row, may end a row's episode (<see cref="DecisionRows.Interrupt"/>) or leave the choice to the game's heuristic (<see cref="DecisionRows.PlayHeuristic"/>).</summary>
    void Decide(DecisionRows rows);
    /// <summary>A game metric <paramref name="agent"/> recorded since its last decision, its episode's end included.</summary>
    void Record(int agent, Metric metric, float value, TableVersion version);
    /// <summary>The agent left; its id may be handed out again.</summary>
    void Departed(int agent);
}
