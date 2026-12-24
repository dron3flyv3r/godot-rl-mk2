using Godot;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

/// <summary>
/// Every name one language uses to reach the other. Each nested section is mirrored by the same-named inner class
/// of runtime/rl_contract.gd; tests/godot/test_contract_parity.gd fails when the two differ. A feature adds a
/// section in a file of its own (<c>partial class RLContract</c>).
/// </summary>
[GdMirror(RLContract.Script)]
internal static partial class RLContract
{
    /// <summary>The GDScript twin of every section and slot enum here.</summary>
    internal const string Script = "res://addons/godot_rl/runtime/rl_contract.gd";

    /// <summary>The one protocol member of an agent node, in both languages.</summary>
    [GdMirror(Script, Member = "RLAgentContract")]
    public static class Agent
    {
        public static readonly StringName Core = "_rl_core";
    }

    /// <summary>The protocol member of an <c>RLTeam</c>.</summary>
    [GdMirror(Script, Member = "RLTeamContract")]
    public static class Team
    {
        public static readonly StringName Core = "_rl_team";
        /// <summary>Max Size, on the object <see cref="Core"/> returns.</summary>
        public static readonly StringName MaxSize = "max_size";
    }

    /// <summary>
    /// Methods of the object <c>_rl_core()</c> returns, called once per agent at registration or by game-facing
    /// facades (<c>RL.add_reward</c>, <c>RL.record</c>), never per tick from C#.
    /// </summary>
    [GdMirror(Script, Member = "RLCore")]
    public static class Core
    {
        public static readonly StringName
            SetExternal = "set_external", IsExternal = "is_external",
            AddReward = "add_reward", EndEpisode = "end_episode", Interrupt = "interrupt",
            SitOut = "sit_out", JoinMatch = "join_match", IsSittingOut = "is_sitting_out", HandOverTo = "hand_over_to",
            Pause = "pause", Resume = "resume", IsPaused = "is_paused", Team = "team",
            Record = "record",
            RecordByName = "record_by_name", AddRewardByName = "add_reward_by_name",
            Body = "body", Behavior = "behavior", ModelOverride = "model_override", SetModelOverride = "set_model_override",
            SetHeuristicOverride = "set_heuristic_override", EpisodeCount = "episode_count",
            EpisodeSteps = "episode_steps", EpisodeReward = "episode_reward",
            ActionSpec = "action_spec", ObservationSpec = "observation_spec",
            ParamDraw = "param_draw", DecisionPeriod = "decision_period", RepeatActions = "repeat_actions",
            DecidesOnRequest = "decides_on_request", RequestDecision = "request_decision";
    }

    /// <summary>
    /// The GDScript stepper's batch methods: one call per phase per tick for all GDScript agents. Packed results
    /// are reused between ticks; their slots are <see cref="CloseSlot"/>, <see cref="DecisionSlot"/>,
    /// <see cref="RecordSlot"/>.
    /// </summary>
    [GdMirror(Script, Member = "RLStepper")]
    public static class Stepper
    {
        public static readonly StringName
            Agents = "agents", Version = "version", SetDrivenExternally = "set_driven_externally",
            CloseAll = "close_all", BeginAll = "begin_all", ApplyActions = "apply_actions", EndAll = "end_all",
            TakeRecords = "take_records";
    }

    [GdMirror(Script, Member = "RLBehaviorContract")]
    public static class Behavior
    {
        public static readonly StringName Mode = "mode", Model = "model", Deterministic = "deterministic",
            Name = "behavior_name", DisplayName = "get_display_name", Algorithm = "algorithm",
            AlgorithmOr = "algorithm_or", AlgorithmIgnored = "algorithm_ignored", Network = "network";
    }

    [GdMirror(Script, Member = "RLMeta")]
    public static class Meta
    {
        public static readonly StringName AgentOfBody = "_rl_agent", Role = "godot_rl_role",
            ParamProvider = "godot_rl_param_provider", GdStepper = "godot_rl_gd_stepper", Seed = "godot_rl_seed";
    }

    /// <summary>Methods of an arena (<c>RLEnvironment</c>) C# calls.</summary>
    [GdMirror(Script, Member = "RLArena")]
    public static class Arena
    {
        public static readonly StringName ResetIndex = "reset_index", EndMatch = "end_match", EndMatchDraw = "end_match_draw";
    }

    /// <summary>
    /// Keys of the Dictionary a param provider returns for one episode: a <c>ParamDraw</c> plus values (field name → the
    /// field's flat values, which its GDScript value kind decodes).
    /// </summary>
    [GdMirror(Script, Member = "RLParamDraw")]
    public static class ParamDraw
    {
        public static readonly StringName Stage = "stage", TableVersion = "table_version", Label = "label",
            Revisit = "revisit", Values = "values";
    }

    [GdMirror(Script, Member = "RLGroup")]
    public static class Group
    {
        public static readonly StringName Agents = "_rl_agents";
    }

    [GdMirror(Script, Member = "RLScripts")]
    public static class Scripts
    {
        public const string Behavior = "res://addons/godot_rl/runtime/rl_behavior.gd";
        public const string Environment = "res://addons/godot_rl/runtime/env/rl_environment.gd";
    }

    [GdMirror(Script, Member = "RLDiagnosticCodes")]
    public static class DiagnosticCodes
    {
        public static readonly DiagnosticCode AgentUnknownMode = new("agent.unknown_mode", Severity.Error,
            "A behavior's Mode holds a value that is not Train, Inference or Heuristic.",
            "Open the behavior and pick its Mode again in the Inspector.");
        public static readonly DiagnosticCode ContractDecisionLength = new("contract.decision_length", Severity.Error,
            "The training sent a different number of action values than the agents take.",
            "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
        public static readonly DiagnosticCode BehaviorDuplicateName = new("behavior.duplicate_name", Severity.Error,
            "Two different behavior files in the scene have the same name.",
            "Give each behavior its own Behavior Name (or file name), or let the agents that should share a policy share one behavior file.");
        public static readonly DiagnosticCode BehaviorNoAlgorithm = new("behavior.no_algorithm", Severity.Error,
            "A behavior trains, but it has no algorithm: the Academy has no Default Algorithm and the behavior overrides none.",
            "Give the behavior an algorithm (turn on its Override Algorithm and set its Algorithm), or set Default Algorithm on the RLAcademy (New RLPpoConfig).");
        public static readonly DiagnosticCode AgentShapeDiffers = new("agent.shape_differs", Severity.Error,
            "An agent sees a different number of values than the other agents of its behavior.",
            "Agents of one behavior must observe the same values and take the same actions: give the odd agent the same observations, sensors and action set, or its own behavior.");
    }
}

/// <summary>
/// Columns of <c>close_all()</c>'s packed Array: the steps that closed this tick, one entry per closed step.
/// <c>Agents</c> are stepper indices; <c>FinalObservations</c> holds one observation per ended step (terminated or
/// truncated), in order. <c>PaidTeams</c> and <c>PaidAmounts</c>: the rewards of whole teams (instance ids) since the last call.
/// </summary>
[GdMirror(RLContract.Script)]
internal enum CloseSlot
{
    Agents, Rewards, Outcomes, FinalObservations, Episodes, PaidTeams, PaidAmounts,
    Count,
}

/// <summary>
/// Columns of <c>begin_all()</c>'s packed Array: the externally decided agents that decide this tick, observations
/// and masks concatenated in <c>Agents</c> order. <c>Teams</c>: each one's team (instance id), 0 without one.
/// <c>OverTeams</c>: the teams whose match was reset before these decisions. <c>Matches</c>: the environments that began a match, one after
/// the other as <see cref="MatchSlot"/> values, then what they count.
/// </summary>
[GdMirror(RLContract.Script)]
internal enum DecisionSlot
{
    Agents, Observations, Masks, Teams, OverTeams, Matches,
    Count,
}

/// <summary>
/// The fixed values of one match in <c>DecisionSlot.Matches</c>. <c>Decided</c>: 1 when the game said how the match before ended.
/// <c>Sides</c>: how many id and rank pairs follow; 0 before the first match. <c>Members</c>: how many agents of the
/// match that begins follow those: the instance ids of each one's side and behavior, and 1 when it plays from the start.
/// </summary>
[GdMirror(RLContract.Script)]
internal enum MatchSlot
{
    Environment, Decided, Sides, Members,
    Count,
}

/// <summary>Slots of one ended episode in <c>CloseSlot.Episodes</c>: the <c>RLEpisodeSummary</c> fields.</summary>
[GdMirror(RLContract.Script)]
internal enum EpisodeSlot
{
    Agent, Reward, Length, Result, Stage, TableVersion, Sources,
    Count,
}

/// <summary>
/// Columns of <c>take_records()</c>: game metrics recorded since the last call, with the recording agent. The
/// <c>Declared…</c> columns carry each metric's reduce, format and label once, with the first record of its name
/// (again only when a name comes back with another reduce or format); read them before the records.
/// </summary>
[GdMirror(RLContract.Script)]
internal enum RecordSlot
{
    Agents, Metrics, Values, TableVersions,
    DeclaredMetrics, DeclaredReduces, DeclaredFormats, DeclaredLabels,
    Count,
}
