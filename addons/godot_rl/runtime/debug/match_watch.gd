@tool
extends RefCounted
## Fills a MatchState for the inspected agent, only when a report is made. Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const RLMatchState := preload("res://addons/godot_rl/runtime/debug/records/match_state.gd")
const RLMatchSideState := preload("res://addons/godot_rl/runtime/debug/records/match_side_state.gd")
const RLSidePlayerState := preload("res://addons/godot_rl/runtime/debug/records/side_player_state.gd")
const SideName := preload("res://addons/godot_rl/runtime/teams/side_name.gd")
const RLStatus := RLMatchSideState.RLStatus
## An agent of a side with a status earlier in this list speaks for the side.
const MOST_ACTIVE_FIRST: Array[RLStatus] = [RLStatus.PLAYING, RLStatus.WAITS_FOR_TURN, RLStatus.PAUSED, RLStatus.JOINING, RLStatus.DONE, RLStatus.SITS_OUT]


static func fill(state: RLMatchState, agent: Node, academy: RLAcademy) -> void:
	state.exists = false
	state.turn = ""
	state.others.clear()
	var environment := RL.environment_of(agent)
	if environment == null:
		return
	var agents_of := {}
	for member in environment.agents():
		agents_of.get_or_add(RL.side_of(member), []).append(member)
	if agents_of.size() < 2:
		return
	state.exists = true
	var own := RL.side_of(agent)
	state.side = _side(own, [agent], environment, academy)
	for side: Node in agents_of:
		if side != own:
			state.others.append(_side(side, agents_of[side], environment, academy))
	state.turn = _turn(environment)


static func _side(side: Node, agents: Array, environment: RLEnvironment, academy: RLAcademy) -> RLMatchSideState:
	var made := RLMatchSideState.new()
	made.name = SideName.of(side, environment)
	var speaker: Node = agents[0]
	for agent: Node in agents:
		if MOST_ACTIVE_FIRST.find(_status(agent)) < MOST_ACTIVE_FIRST.find(_status(speaker)):
			speaker = agent
	made.status = _status(speaker)
	_fill_player(made.player, speaker, side, academy)
	return made


static func _status(agent: Node) -> RLStatus:
	var core := _core_of(agent)
	if core.is_sitting_out():
		return RLStatus.SITS_OUT
	if core.is_joining():
		return RLStatus.JOINING
	if core.awaits_begin():
		return RLStatus.DONE
	if core.is_paused():
		return RLStatus.PAUSED
	return RLStatus.WAITS_FOR_TURN if core.decides_on_request() and not core.is_asked() else RLStatus.PLAYING


static func _fill_player(player: RLSidePlayerState, agent: Node, side: Node, academy: RLAcademy) -> void:
	var core := _core_of(agent)
	if core.is_external() and academy != null:
		player.read(academy.player_of(side))
		return
	var behavior: RLBehavior = core.behavior()
	var model: RLModel = core.model_override()
	if core.plays_heuristic():
		player.kind = RLSidePlayerState.RLKind.HEURISTIC
	elif model != null:
		_plays_model(player, model)
	elif behavior == null or behavior.mode == RLBehavior.BehaviorMode.HEURISTIC:
		player.kind = RLSidePlayerState.RLKind.HEURISTIC
	elif behavior.mode == RLBehavior.BehaviorMode.INFERENCE:
		_plays_model(player, behavior.model)
	else:
		player.kind = RLSidePlayerState.RLKind.RANDOM


static func _plays_model(player: RLSidePlayerState, model: RLModel) -> void:
	player.kind = RLSidePlayerState.RLKind.MODEL
	if model != null:
		player.name = model.resource_path.get_file()


static func _turn(environment: RLEnvironment) -> String:
	for child in environment.find_children("*", "", true, false):
		if child is RLTurnOrder and RL.environment_of(child) == environment:
			var current: Node = child.current_player()
			return SideName.of(current, environment) if current != null else ""
	return ""


static func _core_of(agent: Node) -> RefCounted:
	return agent.call(RLContract.RLAgentContract.CORE)
