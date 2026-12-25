using Godot;
using GodotRL.Actions;
using GodotRL.Observations;

namespace GodotRL.Bridge;

/// <summary>
/// One agent as the Academy sees it, whatever language it is written in: its node, behavior and specs, and the
/// group that ticks it.
/// </summary>
internal interface IAgent
{
    IAgentGroup Group { get; }
    /// <summary>The agent's index in its group's columns.</summary>
    int GroupIndex { get; }
    Node Body { get; }
    /// <summary>Null when the agent has no behavior (it plays its heuristic).</summary>
    BehaviorRef? Behavior { get; }
    ObservationSpec Observation { get; }
    /// <summary>What the agent declares it observes, known without running the game; a session checks it against <see cref="Observation"/>.</summary>
    DeclaredObservation Declared { get; }
    ActionSpec Actions { get; }
    /// <summary>Physics ticks between two decisions of this agent (its own when it overrides, else its behavior's).</summary>
    int DecisionPeriod { get; }
    /// <summary>The agent decides only when the game asks, so its period and repeat do not count.</summary>
    bool DecidesOnRequest { get; }
    /// <summary>Whether the agent repeats its last action on the ticks between decisions (its own or its behavior's).</summary>
    bool RepeatActions { get; }
    /// <summary>Decided outside the agent (a training session); set by the stepper when it claims the agent.</summary>
    bool IsExternal { get; set; }
    /// <summary>The agent plays <paramref name="model"/> (an <c>RLModel</c>) whatever its behavior's mode.</summary>
    void PlayModel(Resource model);
    /// <summary>While set, the game's <c>_heuristic()</c> answers this external agent's decisions, not the row it is given.</summary>
    void PlayHeuristic(bool plays);
    /// <summary>Ends the agent's episode at its next step as truncated (interrupted), as its own max decisions do.</summary>
    void Interrupt();
}
