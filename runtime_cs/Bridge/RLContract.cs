using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// Every name one language uses to reach the other. runtime/rl_contract.gd holds the same names;
/// tests/godot/test_contract.gd fails when the two differ.
/// </summary>
internal static class RLContract
{
    /// <summary>The one protocol member of an agent node, in both languages.</summary>
    public static class Agent
    {
        public static readonly StringName Core = "_rl_core";
    }

    /// <summary>Methods of the object <c>_rl_core()</c> returns (the GDScript agent runtime).</summary>
    public static class Core
    {
        public static readonly StringName
            TickClose = "tick_close", TickBegin = "tick_begin", TickEnd = "tick_end",
            Decision = "decision", SetActionValues = "set_action_values", SetExternal = "set_external",
            IsExternal = "is_external", DecideLocally = "decide_locally", EndForReset = "end_for_reset",
            AddReward = "add_reward", EndEpisode = "end_episode", Interrupt = "interrupt",
            Body = "body", Behavior = "behavior", ModelOverride = "model_override", EpisodeCount = "episode_count",
            EpisodeSteps = "episode_steps", EpisodeReward = "episode_reward",
            ActionSpec = "action_spec", ObservationSpec = "observation_spec",
            ParamDraw = "param_draw";
    }

    public static class Behavior
    {
        public static readonly StringName Mode = "mode", Model = "model", Deterministic = "deterministic",
            Name = "behavior_name", Algorithm = "algorithm";
    }

    public static class Meta
    {
        public static readonly StringName AgentOfBody = "_rl_agent", Role = "godot_rl_role",
            ParamProvider = "godot_rl_param_provider";
    }

    public static class Group
    {
        public static readonly StringName Agents = "_rl_agents";
    }

    public static class Scripts
    {
        public const string Behavior = "res://addons/godot_rl/runtime/rl_behavior.gd";
    }

    public static class DiagnosticCodes
    {
        public const string AgentUnknownMode = "agent.unknown_mode";
        public const string ContractDecisionLength = "contract.decision_length";
    }
}

/// <summary>Named slots of the packed decision Array. Count is asserted on both sides.</summary>
internal enum DecisionSlot
{
    Observation, Mask, Outcome, Reward, FinalObservation,
    EpisodeReward, EpisodeLength, SourceTotals, Result, Stage, TableVersion, MemoryReset,
    Count,
}
