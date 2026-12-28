# docs: internal
class_name RLObservationRecorder
extends Node
## Records the game it is in: for every agent that decides, what its network got, what it was allowed to do, what it does and what the step before earned,
## at the moment between the decisions and the actions of a tick. RLRecordMode adds it to the scene. It ends the game after the
## steps or the whole episodes it was asked for; however the game ends, the file is finished. A game without a recorder does none of this.

const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const RecordingCodes := preload("res://addons/godot_rl/runtime/launch/recording/recording_codes.gd")
const RecordingHeader := preload("res://addons/godot_rl/runtime/launch/recording/recording_header.gd")
const RLRecordingFile := preload("res://addons/godot_rl/runtime/launch/recording/recording_file.gd")
const RLRecordedAgent := preload("res://addons/godot_rl/runtime/launch/recording/recorded_agent.gd")
const RecordedAgents := preload("res://addons/godot_rl/runtime/launch/recording/recorded_agents.gd")
const RLEpisodeShares := preload("res://addons/godot_rl/runtime/launch/recording/episode_shares.gd")
const RLRowBytes := preload("res://addons/godot_rl/runtime/launch/recording/row_bytes.gd")
const RLGamePace := preload("res://addons/godot_rl/runtime/launch/recording/game_pace.gd")
const PhysicsTicks := preload("res://addons/godot_rl/runtime/agents/physics_ticks.gd")
## A game without a window ends when nothing was recorded for so long, in seconds of game time: nobody can go on with it there.
const PATIENCE_SECONDS := 60.0

## The recorder of this game; null when it is not recorded.
static var current: RLObservationRecorder

var _request: RLLaunchRequest
var _options: RLRecordOptions
var _pace: RLGamePace
var _file: RLRecordingFile
var _row_bytes: RLRowBytes
## What the recorded agents see and do; an agent with another spec is left out.
var _observation_spec := {}
var _action_spec := {}
var _behavior := ""
var _agents := RecordedAgents.new()
## Null when steps were asked for.
var _shares: RLEpisodeShares
## Instance ids of the cores left out for their specs.
var _left_out := {}
var _steps := 0
var _episodes := 0
var _whole_episodes := 0
var _ticks_without_step := 0
var _is_done := false
var _cannot_write := false


func _init(request: RLLaunchRequest) -> void:
	name = &"RLObservationRecorder"
	_request = request
	_options = request.options
	if _options.episodes > 0:
		_shares = RLEpisodeShares.new(_options.episodes)
	_pace = RLGamePace.new(_options.real_time)
	process_physics_priority = AgentStepper.PRIORITY + 1
	process_priority = AgentStepper.PRIORITY


func _enter_tree() -> void:
	current = self
	AgentStepper.ensure(get_tree()).decided.connect(_on_decided)
	if is_instance_valid(RLGameLink.current):
		RLGameLink.current.run_ended.connect(_on_run_ended)


func _exit_tree() -> void:
	_finish()
	if current == self:
		current = null


func fill(report: RLRecordingReport) -> void:
	report.steps = _steps
	report.asked_steps = _options.steps if _shares == null else 0
	report.episodes = _episodes
	report.whole_episodes = _whole_episodes
	report.asked_episodes = _options.episodes
	report.file = ProjectSettings.globalize_path(_file.path) if _file != null else ""


func _physics_process(_delta: float) -> void:
	if _is_done:
		return
	_pace.ticked()
	_ticks_without_step += 1
	if DisplayServer.get_name() == "headless" and _ticks_without_step >= PhysicsTicks.in_seconds(PATIENCE_SECONDS):
		_end_game()


func _process(_delta: float) -> void:
	if _is_done:
		return
	_pace.frame_ended()
	if _file != null and not _file.write_when_due():
		_stop_unwritten()


func _on_decided() -> void:
	if _is_done:
		return
	for agent in _agents.living():
		_note_step_before(agent)
	if _shares != null and _shares.are_recorded(_whole_episodes):
		_end_game()
		return
	var deciding := _deciding()
	if _shares != null:
		_shares.deal(_agents.living(), _whole_episodes)
	for agent in deciding:
		if _is_done:
			return
		_record(agent, agent.core())


## The recorded agents that decided in this tick, with the new ones.
func _deciding() -> Array[RLRecordedAgent]:
	var found: Array[RLRecordedAgent] = []
	for node: Node in AgentStepper.current().agents():
		if node == null:
			continue
		var core: RefCounted = node.call(RLContract.RLAgentContract.CORE)
		var agent := _agent_of(core) if core.has_decided() else null
		if agent != null:
			found.append(agent)
		if _is_done:
			break
	return found


func _note_step_before(agent: RLRecordedAgent) -> void:
	var core := agent.core()
	var ended := agent.take_end()
	if ended != null:
		_file.add_end(agent.number, agent.episode, ended.result, core.close_reward)
		_whole_episodes += 1
	elif core.closed_step:
		agent.reward = core.close_reward


func _record(agent: RLRecordedAgent, core: RefCounted) -> void:
	if not agent.is_in_episode and not _may_begin(agent):
		agent.skip_step()
		return
	_episodes += int(not agent.is_in_episode)
	agent.begin_step()
	_file.add_step(agent.number, agent.episode, agent.step, _row_bytes.of(core.observation()), core.mask(), core.action_set().get_values(),
			agent.reward)
	agent.end_step()
	_steps += 1
	_ticks_without_step = 0
	if _shares == null and _steps >= _options.steps:
		_end_game()


## A recording of whole episodes never begins inside one, and not one more than the agent's share.
func _may_begin(agent: RLRecordedAgent) -> bool:
	return _shares == null or agent.is_at_start and agent.whole_episodes < agent.share


## The agent in the recording; null for one that is not recorded.
func _agent_of(core: RefCounted) -> RLRecordedAgent:
	var known := _agents.of(core)
	if known != null:
		return known
	if _left_out.has(core.get_instance_id()) or not _is_asked_for(core):
		return null
	if _file == null and not _begin_file(core):
		return null
	if core.observation_spec() == _observation_spec and core.action_spec() == _action_spec:
		return _agents.add(core)
	_left_out[core.get_instance_id()] = true
	RLLog.warn_once(RecordingCodes.OTHER_SPECS, "Agents with other observations or actions than the recorded ones are left out.",
			_request.scene)
	return null


func _is_asked_for(core: RefCounted) -> bool:
	var plays_model := not _request.model.is_empty()
	if plays_model and core.model_override() == null:
		return false
	var behavior := RecordingHeader.behavior_of(core)
	if not _options.behavior.is_empty():
		return behavior == _options.behavior
	return plays_model or _row_bytes == null or behavior == _behavior


## The first agent recorded says what the recording is of.
func _begin_file(core: RefCounted) -> bool:
	_observation_spec = core.observation_spec().duplicate(true)
	_action_spec = core.action_spec().duplicate(true)
	_behavior = RecordingHeader.behavior_of(core)
	_row_bytes = RLRowBytes.new(_observation_spec)
	var file := RLRecordingFile.new()
	if not file.open(_options.file, RecordingHeader.text_for(core, _model_of(core), _request.scene, _count_agents())):
		_stop_unwritten()
		return false
	_file = file
	return true


## The header's entry of the model that plays; null when none does.
func _model_of(core: RefCounted) -> Variant:
	var model: RLModel = core.playing_model()
	if model == null:
		return null
	return RecordingHeader.model_of(model, model.resource_path if not model.resource_path.is_empty() else _request.model)


func _count_agents() -> int:
	return AgentStepper.current().agents().filter(func(node: Node) -> bool:
		return node != null and _is_asked_for(node.call(RLContract.RLAgentContract.CORE))).size()


func _stop_unwritten() -> void:
	_cannot_write = true
	_end_game()


func _on_run_ended(_check: RLSceneCheckReport) -> void:
	_finish()


func _end_game() -> void:
	_finish()
	if is_instance_valid(RLGameLink.current):
		RLGameLink.current.stop()


func _finish() -> void:
	if _is_done:
		return
	_is_done = true
	_pace.restore()
	if _file != null and not _file.close():
		_cannot_write = true
	if _cannot_write:
		RLLog.error_once(RecordingCodes.NOT_WRITTEN, "The recording cannot be written.", _options.file)
	elif _file == null:
		RLLog.error_once(RecordingCodes.NOTHING_RECORDED, "No agent decided anything, so nothing was recorded.", _request.scene)
	else:
		RLLog.info("Recorded %d steps in %d episodes: %s" % [_steps, _episodes, ProjectSettings.globalize_path(_file.path)])
	if is_instance_valid(RLGameLink.current):
		var report := RLRecordingReport.new()
		fill(report)
		RLGameLink.current.send(report)
