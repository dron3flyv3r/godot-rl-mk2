@tool
extends RefCounted
## Fills a MatchState for the inspected agent, only when a report is made. Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const MatchState := preload("res://addons/godot_rl/runtime/debug/records/match_state.gd")
const MatchSideState := preload("res://addons/godot_rl/runtime/debug/records/match_side_state.gd")
const SidePlayerState := preload("res://addons/godot_rl/runtime/debug/records/side_player_state.gd")
const SideName := preload("res://addons/godot_rl/runtime/teams/side_name.gd")
const Status := MatchSideState.Status
## An agent of a side with a status earlier in this list speaks for the side.
const MOST_ACTIVE_FIRST: Array[Status] = [Status.PLAYING, Status.WAITS_FOR_TURN, Status.PAUSED, Status.JOINING, Status.DONE, Status.SITS_OUT]


static func fill(state: MatchState, agent: Node, academy: RLAcademy) -> void:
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


static func _side(side: Node, agents: Array, environment: RLEnvironment, academy: RLAcademy) -> MatchSideState:
	var made := MatchSideState.new()
	made.name = SideName.of(side, environment)
	var speaker: Node = agents[0]
	for agent: Node in agents:
		if MOST_ACTIVE_FIRST.find(_status(agent)) < MOST_ACTIVE_FIRST.find(_status(speaker)):
			speaker = agent
	made.status = _status(speaker)
	_fill_player(made.player, speaker, side, academy)
	return made


static func _status(agent: Node) -> Status:
	var core := _core_of(agent)
	if core.is_sitting_out():
		return Status.SITS_OUT
	if core.is_joining():
		return Status.JOINING
	if core.awaits_begin():
		return Status.DONE
	if core.is_paused():
		return Status.PAUSED
	return Status.WAITS_FOR_TURN if core.decides_on_request() and not core.is_asked() else Status.PLAYING


static func _fill_player(player: SidePlayerState, agent: Node, side: Node, academy: RLAcademy) -> void:
	var core := _core_of(agent)
	if core.is_external() and academy != null:
		player.read(academy.player_of(side))
		return
	var behavior: RLBehavior = core.behavior()
	var model: RLModel = core.model_override()
	if core.plays_heuristic():
		player.kind = SidePlayerState.Kind.HEURISTIC
	elif model != null:
		_plays_model(player, model)
	elif behavior == null or behavior.mode == RLBehavior.BehaviorMode.HEURISTIC:
		player.kind = SidePlayerState.Kind.HEURISTIC
	elif behavior.mode == RLBehavior.BehaviorMode.INFERENCE:
		_plays_model(player, behavior.model)
	else:
		player.kind = SidePlayerState.Kind.RANDOM


static func _plays_model(player: SidePlayerState, model: RLModel) -> void:
	player.kind = SidePlayerState.Kind.MODEL
	if model != null:
		player.name = model.resource_path.get_file()


static func _turn(environment: RLEnvironment) -> String:
	for child in environment.find_children("*", "", true, false):
		if child is RLTurnOrder and RL.environment_of(child) == environment:
			var current: Node = child.current_player()
			return SideName.of(current, environment) if current != null else ""
	return ""


static func _core_of(agent: Node) -> RefCounted:
	return agent.call(Contract.Agent.CORE)
