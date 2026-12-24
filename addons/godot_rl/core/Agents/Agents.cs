using GodotRL.Data;
using GodotRL.Discovery;

namespace GodotRL.Agents;

/// <summary>
/// Where an agent is in its episode lifecycle. Mirrored as the <c>AgentPhase</c> enum of
/// <c>episode_state_machine.gd</c> (same names and values).
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/agents/episode_state_machine.gd", Member = "RLAgentPhase")]
public enum AgentPhase : byte { Unbound = 0, AwaitingBegin = 1, Acting = 2, SittingOut = 3, Joining = 4 }

/// <summary>
/// What the game asked for the open step: end the episode (terminal) or interrupt it (truncated, the value
/// bootstraps). <see cref="End"/> wins over <see cref="Interrupt"/>. Mirrored as the <c>EndRequest</c> enum of
/// <c>rl_contract.gd</c>: internal to the runtime, game code calls <c>end_episode</c> or <c>interrupt</c>.
/// </summary>
[GdMirror("res://addons/godot_rl/runtime/rl_contract.gd")]
public enum EndRequest : byte { None = 0, End = 1, Interrupt = 2 }

/// <summary>What fills an agent's action rows: trainer, model, heuristic, random, or outside code.</summary>
public interface IActionSource
{
    void Act(DecisionBatch batch);
}
