@tool
extends RefCounted
## Follows the inspected agent for the Agent dock: after every physics tick it notes the reward each source gave in
## the step that closed and keeps each closed step's reward until the next report, and fills an AgentState on demand. Only the inspected agent's observation writer keeps
## its values as given (RLObservationWriter.inspect). Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const RLAgentState := preload("res://addons/godot_rl/runtime/debug/records/agent_state.gd")
const MatchWatch := preload("res://addons/godot_rl/runtime/debug/match_watch.gd")
const RLObservedTensor := preload("res://addons/godot_rl/runtime/debug/records/observed_tensor.gd")

## The most closed steps kept between two reports; past it the oldest are dropped.
const RECENT_LIMIT := 1024

var agent: Node
var _core: RefCounted
## RLRewardSource (null: unlabeled) -> episode total at the end of the previous step, and the last step's share.
var _before := {}
var _step := {}
var _episode_ticks := 0
var _episode := -1
var _recent_steps := PackedInt32Array()
var _recent_rewards := PackedFloat32Array()


func inspect(next: Node) -> void:
	if _core != null and is_instance_valid(agent):
		_core.observation_writer().inspect = false
	agent = next
	_core = next.call(RLContract.RLAgentContract.CORE) if next != null else null
	_before = {}
	_step = {}
	_episode = -1
	_recent_steps.clear()
	_recent_rewards.clear()
	if _core != null:
		_core.observation_writer().inspect = true


func is_watching() -> bool:
	return _core != null and is_instance_valid(agent)


## After the stepper's tick: the closing step's reward by source, and the episode clock.
func observe() -> void:
	if not is_watching():
		return
	if _core.episode_count() != _episode:
		_episode = _core.episode_count()
		_episode_ticks = 0
	_episode_ticks += 1
	if not _core.closed_step:
		return
	var totals: Dictionary = _core.ended_summary.sources if _core.ended_summary != null else _core.episode_reward_by_source()
	_step = {}
	for source in totals:
		_step[source] = totals[source] - _before.get(source, 0.0)
	_before = {} if _core.ended_summary != null else totals.duplicate()
	_keep_recent(_core.ended_summary.length if _core.ended_summary != null else _core.episode_steps(), _core.close_reward)


func _keep_recent(step: int, reward: float) -> void:
	if _recent_steps.size() >= RECENT_LIMIT:
		_recent_steps.remove_at(0)
		_recent_rewards.remove_at(0)
	_recent_steps.append(step)
	_recent_rewards.append(reward)


## True when the step that closed this tick got a reward from one of the sources named in `source_names`.
func rewarded_by(source_names: PackedStringArray) -> bool:
	if not is_watching() or not _core.closed_step:
		return false
	for source in _step:
		if _step[source] != 0.0 and source_names.has(_name_of(source)):
			return true
	return false


static func _name_of(source: RLRewardSource) -> String:
	return String(source.name) if source != null else String(RLStd.RLRewards.UNLABELED)


func fill(state: RLAgentState, link: Node) -> bool:
	if not is_watching():
		return false
	state.path = agent.get_path()
	var behavior: RLBehavior = _core.behavior()
	state.behavior = behavior.get_display_name() if behavior != null else ""
	state.decision_period = _core.decision_period()
	state.repeat_actions = _core.repeat_actions()
	state.episode = _core.episode_count()
	state.episode_step = _core.episode_steps()
	state.max_decisions = _core.settings.max_decisions if _core.settings.max_decisions > 0 else null
	state.lesson = _core.draw_stage() if _core.draw_stage() != RLContract.RLStageRef.NONE else null
	state.episode_seconds = float(_episode_ticks) * Engine.time_scale / Engine.physics_ticks_per_second
	state.step_reward = _core.close_reward
	state.episode_reward = _core.episode_reward()
	state.recent_steps = _recent_steps
	state.recent_rewards = _recent_rewards
	_recent_steps = PackedInt32Array()
	_recent_rewards = PackedFloat32Array()
	_fill_sources(state)
	_fill_observation(state)
	_fill_action(state)
	MatchWatch.fill(state.match_, agent, link.academy())
	state.paused = link.get_tree().paused
	state.pause_sources = link.pause_sources
	return true


func _fill_sources(state: RLAgentState) -> void:
	var episode: Dictionary = _core.episode_reward_by_source()
	var sources := episode.keys()
	for source in _step:
		if not sources.has(source):
			sources.append(source)
	state.source_names.resize(sources.size())
	state.source_step.resize(sources.size())
	state.source_episode.resize(sources.size())
	for i in sources.size():
		var source: RLRewardSource = sources[i]
		state.source_names[i] = _name_of(source)
		state.source_step[i] = _step.get(source, 0.0)
		state.source_episode[i] = episode.get(source, 0.0)


func _fill_observation(state: RLAgentState) -> void:
	var writer: RLObservationWriter = _core.observation_writer()
	var count := writer.raw_values.size()
	state.observation_names = writer.names.slice(0, count)
	state.observation_labels = writer.labels.slice(0, count)
	state.observation_raw = writer.raw_values
	state.observation_low = writer.raw_low
	state.observation_high = writer.raw_high
	var row := _core.observation() as PackedFloat32Array
	state.observation_scaled = row.slice(0, count)
	state.tensors.clear()
	var offset := count
	for i in writer.tensor_keys.size():
		var key: RLObservationKey = writer.tensor_keys[i]
		var tensor := RLObservedTensor.new()
		tensor.name = writer.tensor_names[i] if i < writer.tensor_names.size() else String(key.name)
		tensor.shape = key.shape
		tensor.low = key.low
		tensor.high = key.high
		tensor.is_image = key.is_image
		if not key.is_image:
			tensor.raw = writer.raw_tensor_values.slice(offset - count, offset - count + key.size)
			tensor.scaled = row.slice(offset, offset + key.size)
		state.tensors.append(tensor)
		offset += key.size


func _fill_action(state: RLAgentState) -> void:
	state.action_names.clear()
	state.mask_names.clear()
	var actions: RLActionSet = _core.action_set()
	if actions == null:
		state.action_values = PackedFloat32Array()
		state.mask = PackedByteArray()
		return
	for field in actions.schema().fields:
		for i in field.size:
			state.action_names.append(String(field.name) if field.size == 1 else "%s/%d" % [field.name, i])
		if field.space_discrete:
			for choice in field.mask_size():
				var label := field.labels[choice] if choice < field.labels.size() else str(choice)
				state.mask_names.append("%s/%s" % [field.name, label])
	state.action_values = actions.get_values()
	state.mask = _core.mask()
