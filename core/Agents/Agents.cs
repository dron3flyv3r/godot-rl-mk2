using System;
using GodotRL.Data;

namespace GodotRL.Agents;

/// <summary>Where an agent is in its step. Mirrored in <c>agent_runtime.gd</c> (same values).</summary>
public enum AgentPhase : byte { Idle = 0, Deciding = 1, Acting = 2, Ending = 3 }

/// <summary>What the game asked at the end of a step. Mirrored (same values).</summary>
public enum EndRequest : byte { None = 0, Terminate = 1, Truncate = 2 }

/// <summary>What fills an agent's action rows: trainer, model, heuristic, random, or outside code.</summary>
public interface IActionSource
{
    void Act(DecisionBatch batch);
}

/// <summary>Seam for the C# agent twin: one agent's typed decision input. Not in the core.</summary>
public readonly record struct DecisionInput(int Agent, ReadOnlyMemory<float> Observation, ReadOnlyMemory<byte> Mask);
