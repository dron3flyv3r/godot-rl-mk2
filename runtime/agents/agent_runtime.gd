extends RefCounted
## The agent core every GDScript agent node returns from _rl_core(). The GDScript stepper ticks it
## (driven by the C# stepper in a batch when training, on its own otherwise); C# reaches it only
## through the Core names in rl_contract.gd. Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const EpisodeStateMachine := preload("res://addons/godot_rl/runtime/agents/episode_state_machine.gd")
const RewardLedger := preload("res://addons/godot_rl/runtime/agents/reward_ledger.gd")

var _body: Node
var _behavior: RLBehavior
var _episode := EpisodeStateMachine.new()
var _ledger := RewardLedger.new()
var _writer := RLObservationWriter.new()
var _external := false
var _model_override: RLModel
## The current episode's draw: Contract.ParamDraw keys; empty without a curriculum.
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


## The agent entered the tree: bind to the behavior and claim a stepper slot (agent_stepper.ensure()).
## Pending: gd-agent-runtime.
func entered_tree() -> void:
	pass


## The agent left the tree: depart (trained) or release the slot.
func exited_tree() -> void:
	pass


## Phase 1 (from the stepper): close the previous step (reward, outcome) before any agent begins.
func tick_close() -> void:
	push_error("agent_runtime.tick_close: not implemented")


## Phase 2: begin (environment reset, _draw_params(), _on_episode_begin), observe, decide locally
## unless external.
func tick_begin() -> void:
	push_error("agent_runtime.tick_begin: not implemented")


## Phase 2, after actions: _on_actions(), step count, max-steps truncation.
func tick_end() -> void:
	push_error("agent_runtime.tick_end: not implemented")


## Action values in agent units, written into the agent's RLActionSet.
func set_action_values(values: PackedFloat32Array) -> void:
	push_error("agent_runtime.set_action_values: not implemented")


func set_external(value: bool) -> void:
	_external = value


func is_external() -> bool:
	return _external


func end_for_reset() -> void:
	push_error("agent_runtime.end_for_reset: not implemented")


func add_reward(amount: float, source: RLRewardSource = null) -> void:
	_ledger.add(amount, source)


func end_episode(result: RL.EpisodeResult) -> void:
	_episode.request(Contract.EndRequest.END, result)


func interrupt() -> void:
	_episode.request(Contract.EndRequest.INTERRUPT)


## A game metric, queued on the stepper with this episode's table version (RL.record lands here).
func record(metric: RLMetric, value: float) -> void:
	record_by_name(metric.name, metric.reduce, value)


## C# RL.Record lands here: the metric by name and reduce (RLMetric.Reduce values).
func record_by_name(name: StringName, reduce: int, value: float) -> void:
	push_error("agent_runtime.record_by_name: not implemented")


## C# RL.AddReward lands here: the source by name, one RLRewardSource cached per name.
func add_reward_by_name(amount: float, source_name: StringName) -> void:
	push_error("agent_runtime.add_reward_by_name: not implemented")


func episode_count() -> int:
	return _episode.count


func episode_steps() -> int:
	return _episode.steps


func episode_reward() -> float:
	return _ledger.episode_total


## {"branches": [{"name", "kind", "size", "low", "high", "labels", "head"}]} from the agent's
## RLActionSet; "head" (a head id) only when a field chose one through _rl_head_for().
func action_spec() -> Dictionary:
	push_error("agent_runtime.action_spec: not implemented")
	return {}


## {"size", "names", "tensors": [{"name", "shape"}]} from the first collected row: the packed vector's
## size and value names, then each tensor key in write order.
func observation_spec() -> Dictionary:
	push_error("agent_runtime.observation_spec: not implemented")
	return {}


## The current episode's draw (Contract.ParamDraw keys); empty without a curriculum.
func param_draw() -> Dictionary:
	return _param_draw


## The draw's stage, or Contract.StageRef.NONE: what the decision columns and the episode summary carry.
func draw_stage() -> int:
	return _param_draw.get(Contract.ParamDraw.STAGE, Contract.StageRef.NONE)


## The draw's table version (wire form), or Contract.TableVersion.NONE.
func draw_table_version() -> int:
	return _param_draw.get(Contract.ParamDraw.TABLE_VERSION, Contract.TableVersion.NONE)


## Curriculum seam: after the environment reset and before _on_episode_begin(), asks the provider the
## Academy registered in Engine meta (Contract.Meta.PARAM_PROVIDER) for this episode's draw.
func _draw_params() -> void:
	_param_draw = {}
	if Engine.has_meta(Contract.Meta.PARAM_PROVIDER):
		var provider: Callable = Engine.get_meta(Contract.Meta.PARAM_PROVIDER)
		if provider.is_valid():
			_param_draw = provider.call(_body)
