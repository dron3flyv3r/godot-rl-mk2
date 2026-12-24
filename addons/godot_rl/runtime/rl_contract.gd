@tool
extends RefCounted
## Every name one language uses to reach the other. Each section and enum here repeats a C# type marked
## [GdMirror] (RLContract's nested sections, the slot enums, StepOutcome, EndRequest);
## tests/godot/test_contract_parity.gd fails when the two differ.


class RLAgentContract:
	const CORE := &"_rl_core"


## The protocol member of an RLTeam: its team_runtime.gd.
class RLTeamContract:
	const CORE := &"_rl_team"
	## Max Size, on the object CORE returns.
	const MAX_SIZE := &"max_size"


## Methods of the object _rl_core() returns, called once per agent at registration or by the game
## facades (RL.add_reward, RL.record), never per tick from C#.
class RLCore:
	const SET_EXTERNAL := &"set_external"
	const IS_EXTERNAL := &"is_external"
	const ADD_REWARD := &"add_reward"
	const END_EPISODE := &"end_episode"
	const INTERRUPT := &"interrupt"
	const SIT_OUT := &"sit_out"
	const JOIN_MATCH := &"join_match"
	const IS_SITTING_OUT := &"is_sitting_out"
	const HAND_OVER_TO := &"hand_over_to"
	const PAUSE := &"pause"
	const RESUME := &"resume"
	const IS_PAUSED := &"is_paused"
	const TEAM := &"team"
	const RECORD := &"record"
	## By-name twins for C# game code (RL.Record, RL.AddReward): no GDScript key object per call.
	const RECORD_BY_NAME := &"record_by_name"
	const ADD_REWARD_BY_NAME := &"add_reward_by_name"
	const BODY := &"body"
	const BEHAVIOR := &"behavior"
	const MODEL_OVERRIDE := &"model_override"
	const SET_MODEL_OVERRIDE := &"set_model_override"
	const SET_HEURISTIC_OVERRIDE := &"set_heuristic_override"
	const EPISODE_COUNT := &"episode_count"
	const EPISODE_STEPS := &"episode_steps"
	const EPISODE_REWARD := &"episode_reward"
	const ACTION_SPEC := &"action_spec"
	const OBSERVATION_SPEC := &"observation_spec"
	const PARAM_DRAW := &"param_draw"
	## The decision period in force for this agent (its own when it overrides, else its behavior's).
	const DECISION_PERIOD := &"decision_period"
	const DECIDES_ON_REQUEST := &"decides_on_request"
	const REQUEST_DECISION := &"request_decision"
	const REPEAT_ACTIONS := &"repeat_actions"


## The GDScript stepper's batch methods: one call per phase per tick for all GDScript agents.
class RLStepper:
	const AGENTS := &"agents"
	const VERSION := &"version"
	const SET_DRIVEN_EXTERNALLY := &"set_driven_externally"
	const CLOSE_ALL := &"close_all"
	const BEGIN_ALL := &"begin_all"
	const APPLY_ACTIONS := &"apply_actions"
	const END_ALL := &"end_all"
	const TAKE_RECORDS := &"take_records"


class RLBehaviorContract:
	const MODE := &"mode"
	const MODEL := &"model"
	const DETERMINISTIC := &"deterministic"
	const NAME := &"behavior_name"
	const DISPLAY_NAME := &"get_display_name"
	const ALGORITHM := &"algorithm"
	const ALGORITHM_OR := &"algorithm_or"
	const ALGORITHM_IGNORED := &"algorithm_ignored"
	const NETWORK := &"network"


class RLMeta:
	const AGENT_OF_BODY := &"_rl_agent"
	const ROLE := &"godot_rl_role"
	## A Callable the Academy registers while a curriculum runs: (agent: Node, environment:
	## RLEnvironment or null) -> Dictionary with the ParamDraw keys. The agent runtime calls it after
	## the environment reset, before _on_episode_begin().
	const PARAM_PROVIDER := &"godot_rl_param_provider"
	## The GDScript stepper node, created by the first GDScript agent.
	const GD_STEPPER := &"godot_rl_gd_stepper"
	## The run's seed (an int) while an Academy runs: RL.rng_for() derives node streams from it.
	const SEED := &"godot_rl_seed"


## Methods of an arena (RLEnvironment) C# calls.
class RLArena:
	## How many times the arena has reset (agents beginning after one reset share it).
	const RESET_INDEX := &"reset_index"
	const END_MATCH := &"end_match"
	const END_MATCH_DRAW := &"end_match_draw"


## Members of the arena copies nodes (RLArenaCopies, RLArenaCopies3D, from runtime/env/arena_copies_leaf.gd.template)
## C# calls (GodotRL.MultiProcess.ArenaCopiesNode).
class RLArenaCopiesContract:
	## The protocol method every copies node has; C# finds the nodes by it.
	const PROTOCOL := &"_rl_arena_copies"
	## The copy count _ready() builds (a worker sets its layout's count before).
	const COPIES := &"copies"
	## copy_at(index) -> Node: the root of copy `index` once the copies are built, else null.
	const COPY_AT := &"copy_at"
	## The play scene the copies are made of (the editor traces a behavior's network there).
	const SCENE := &"scene"
	## trained_behaviors() -> Array[RLBehavior]: the play scene's behaviors that train in the copies.
	const TRAINED_BEHAVIORS := &"trained_behaviors"


## Keys of the Dictionary a param provider returns: a ParamDraw plus the values (field name -> the
## field's flat values, a PackedFloat32Array its value kind decodes).
class RLParamDraw:
	const STAGE := &"stage"
	const TABLE_VERSION := &"table_version"
	const LABEL := &"label"
	const REVISIT := &"revisit"
	const VALUES := &"values"


class RLGroup:
	const AGENTS := &"_rl_agents"


## Global classes of the C# side that GDScript checks objects against by name, because a script that names them as
## identifiers does not load in an editor without .NET. tests/godot/editor/test_csharp_class_names.gd fails when one is not a
## global class of the project.
class RLCSharpClasses:
	const ALGORITHM_CONFIG := &"RLAlgorithmConfig"
	const OPTIMIZER_CONFIG := &"RLOptimizerConfig"
	const ACADEMY_MODULE := &"RLAcademyModule"
	const CURRICULUM_LEARNING := &"RLCurriculumLearning"


## Properties of RLAcademyModule and RLCurriculumLearning, which are C#.
class RLAcademyModuleContract:
	const BEHAVIORS := &"Behaviors"


class RLCurriculumLearningContract:
	const CURRICULUM := &"Curriculum"


class RLScripts:
	const BEHAVIOR := "res://addons/godot_rl/runtime/rl_behavior.gd"
	const ENVIRONMENT := "res://addons/godot_rl/runtime/env/rl_environment.gd"


class RLDiagnosticCodes:
	const AGENT_UNKNOWN_MODE := &"agent.unknown_mode"
	const CONTRACT_DECISION_LENGTH := &"contract.decision_length"
	const BEHAVIOR_DUPLICATE_NAME := &"behavior.duplicate_name"
	const BEHAVIOR_NO_ALGORITHM := &"behavior.no_algorithm"
	const AGENT_SHAPE_DIFFERS := &"agent.shape_differs"


## GodotRL.Curriculum.StageRef.None.Index: no curriculum stage. Mirrors RLContract.StageRefWire.
class RLStageRef:
	const NONE := -1


## GodotRL.Curriculum.TableVersion.None.ToWire(): no curriculum table. Mirrors RLContract.TableVersionWire.
## GDScript carries the wire int as it came from the draw and never interprets it.
class RLTableVersion:
	const NONE := 0


## Columns of close_all()'s packed Array: the steps that closed this tick. FINAL_OBSERVATIONS holds one
## observation per ended step (terminated or truncated), in order. PAID_TEAMS and PAID_AMOUNTS: the rewards of whole
## teams (instance ids) since the last call.
enum CloseSlot { AGENTS, REWARDS, OUTCOMES, FINAL_OBSERVATIONS, EPISODES, PAID_TEAMS, PAID_AMOUNTS, COUNT }

## Columns of begin_all()'s packed Array: the externally decided agents that decide this tick. TEAMS
## holds each one's team (instance id), or NO_TEAM. MATCHES: the environments that began a match, one after the other as
## MatchSlot values, then what they count.
enum DecisionSlot { AGENTS, OBSERVATIONS, MASKS, TEAMS, OVER_TEAMS, MATCHES, COUNT }

## The fixed values of one match in DecisionSlot.MATCHES. DECIDED: 1 when the game said how the match before ended. SIDES: how
## many id and rank pairs follow; 0 before the first match. MEMBERS: how many agents of the match that
## begins follow those: the instance ids of each one's side and behavior, and 1 when it plays from the start.
enum MatchSlot { ENVIRONMENT, DECIDED, SIDES, MEMBERS, COUNT }
const NO_TEAM := 0

## Slots of one ended episode in CloseSlot.EPISODES (the RLEpisodeSummary fields).
enum EpisodeSlot { AGENT, REWARD, LENGTH, RESULT, STAGE, TABLE_VERSION, SOURCES, COUNT }

## Columns of take_records(): game metrics recorded since the last call. The DECLARED_* columns carry each
## metric's reduce, format and label once, with the first record of its name (again only when a name comes back
## with another reduce or format).
enum RecordSlot {
	AGENTS, METRICS, VALUES, TABLE_VERSIONS,
	DECLARED_METRICS, DECLARED_REDUCES, DECLARED_FORMATS, DECLARED_LABELS,
	COUNT,
}

## Mirrors GodotRL.Training.StepOutcome.
enum StepOutcome { CONTINUED, TERMINATED, TRUNCATED }

## What the game asked for the open step. Mirrors GodotRL.Agents.EndRequest. Internal to the runtime:
## game code calls end_episode() or interrupt().
enum EndRequest { NONE, END, INTERRUPT }
