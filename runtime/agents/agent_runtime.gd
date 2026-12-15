extends RefCounted
## The agent core every GDScript agent node returns from _rl_core(). The C# stepper (training) and the
## GDScript stepper (inference without .NET) drive it through the names in rl_contract.gd only.
## Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const EpisodeStateMachine := preload("res://addons/godot_rl/runtime/agents/episode_state_machine.gd")
const RewardLedger := preload("res://addons/godot_rl/runtime/agents/reward_ledger.gd")

## Mirrors GodotRL.Agents.AgentPhase.
enum Phase { IDLE, DECIDING, ACTING, ENDING }

var _body: Node
var _behavior: RLBehavior
var _episode := EpisodeStateMachine.new()
var _ledger := RewardLedger.new()
var _writer := RLObservationWriter.new()
var _external := false
var _model_override: RLModel
var _param_draw := {}


func _init(body_: Node) -> void:
	_body = body_


func body() -> Node:
	return _body


func behavior() -> RLBehavior:
	return _behavior


func set_behavior(value: RLBehavior) -> void:
	_behavior = value


func model_override() -> RLModel:
	return _model_override


## Phase 1: close the previous step (reward, outcome) for every agent before any agent begins.
func tick_close() -> void:
	push_error("agent_runtime.tick_close: not implemented")


## Phase 2: begin (reset, param draw, _on_episode_begin), observe, decide.
func tick_begin() -> void:
	push_error("agent_runtime.tick_begin: not implemented")


## Phase 2, after actions: _on_actions(), step count, max-steps truncation.
func tick_end() -> void:
	push_error("agent_runtime.tick_end: not implemented")


## The packed decision Array; slots are Contract.DecisionSlot.
func decision() -> Array:
	var packed := []
	packed.resize(Contract.DecisionSlot.COUNT)
	push_error("agent_runtime.decision: not implemented")
	return packed


## Action values in agent units, written into the agent's RLActionSet.
func set_action_values(values: PackedFloat32Array) -> void:
	push_error("agent_runtime.set_action_values: not implemented")


func set_external(value: bool) -> void:
	_external = value


func is_external() -> bool:
	return _external


## Inference without a C# stepper: act with the behavior's model, heuristic or random source.
func decide_locally() -> void:
	push_error("agent_runtime.decide_locally: not implemented")


func end_for_reset() -> void:
	push_error("agent_runtime.end_for_reset: not implemented")


func add_reward(amount: float, source: RLRewardSource = null) -> void:
	_ledger.add(amount, source)


func end_episode(result: int) -> void:
	_episode.request_end(result, Contract.StepOutcome.TERMINATED)


func interrupt() -> void:
	_episode.request_end(0, Contract.StepOutcome.TRUNCATED)


func episode_count() -> int:
	return _episode.count


func episode_steps() -> int:
	return _episode.steps


func episode_reward() -> float:
	return _ledger.episode_total


## {"branches": [{"name", "kind", "size", "low", "high", "labels"}]} from the agent's RLActionSet.
func action_spec() -> Dictionary:
	push_error("agent_runtime.action_spec: not implemented")
	return {}


## {"size", "names"} from the first collected row.
func observation_spec() -> Dictionary:
	push_error("agent_runtime.observation_spec: not implemented")
	return {}


## The parameter values drawn for the current episode (empty without a curriculum).
func param_draw() -> Dictionary:
	return _param_draw


## Curriculum seam: after the environment reset and before _on_episode_begin(), asks the provider the
## Academy registered in Engine meta (Contract.Meta.PARAM_PROVIDER) for this episode's values.
func _draw_params() -> void:
	_param_draw = {}
	if Engine.has_meta(Contract.Meta.PARAM_PROVIDER):
		var provider: Callable = Engine.get_meta(Contract.Meta.PARAM_PROVIDER)
		if provider.is_valid():
			_param_draw = provider.call(_body)
