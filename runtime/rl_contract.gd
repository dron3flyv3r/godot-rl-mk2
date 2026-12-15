@tool
extends RefCounted
## Every name one language uses to reach the other. runtime_cs/Bridge/RLContract.cs holds the same
## names; tests/godot/test_contract.gd fails when the two differ. Sections in LOCAL are GDScript-only.

const LOCAL := [&"Msg"]


class Agent:
	const CORE := &"_rl_core"


class Core:
	const TICK_CLOSE := &"tick_close"
	const TICK_BEGIN := &"tick_begin"
	const TICK_END := &"tick_end"
	const DECISION := &"decision"
	const SET_ACTION_VALUES := &"set_action_values"
	const SET_EXTERNAL := &"set_external"
	const IS_EXTERNAL := &"is_external"
	const DECIDE_LOCALLY := &"decide_locally"
	const END_FOR_RESET := &"end_for_reset"
	const ADD_REWARD := &"add_reward"
	const END_EPISODE := &"end_episode"
	const INTERRUPT := &"interrupt"
	const BODY := &"body"
	const BEHAVIOR := &"behavior"
	const MODEL_OVERRIDE := &"model_override"
	const EPISODE_COUNT := &"episode_count"
	const EPISODE_STEPS := &"episode_steps"
	const EPISODE_REWARD := &"episode_reward"
	const ACTION_SPEC := &"action_spec"
	const OBSERVATION_SPEC := &"observation_spec"
	const PARAM_DRAW := &"param_draw"


class Behavior:
	const MODE := &"mode"
	const MODEL := &"model"
	const DETERMINISTIC := &"deterministic"
	const NAME := &"behavior_name"
	const ALGORITHM := &"algorithm"


class Meta:
	const AGENT_OF_BODY := &"_rl_agent"
	const ROLE := &"godot_rl_role"
	## A Callable the Academy registers while a curriculum runs: (agent: Node) -> Dictionary of drawn
	## values. The agent runtime calls it after the environment reset, before _on_episode_begin().
	const PARAM_PROVIDER := &"godot_rl_param_provider"


class Group:
	const AGENTS := &"_rl_agents"


class Scripts:
	const BEHAVIOR := "res://addons/godot_rl/runtime/rl_behavior.gd"


class DiagnosticCodes:
	const AGENT_UNKNOWN_MODE := &"agent.unknown_mode"
	const CONTRACT_DECISION_LENGTH := &"contract.decision_length"


## Named slots of the packed decision Array. COUNT is asserted on both sides.
enum DecisionSlot { OBSERVATION, MASK, OUTCOME, REWARD, FINAL_OBSERVATION, EPISODE_REWARD,
		EPISODE_LENGTH, SOURCE_TOTALS, RESULT, STAGE, TABLE_VERSION, MEMORY_RESET, COUNT }

## Mirrors GodotRL.Training.StepOutcome.
enum StepOutcome { CONTINUED, TERMINATED, TRUNCATED }


## GDScript-only: debugger messages between the game and the editor.
class Msg:
	const PREFIX := "godot_rl"
