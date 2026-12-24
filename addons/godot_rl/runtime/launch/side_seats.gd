extends RefCounted
## Who plays which side of one environment, for the players of a launch. A player sits with the side it names. When that side is
## gone, the player moves to the new side that replaces it: one that was not there before, with the same behaviors.
## Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SideName := preload("res://addons/godot_rl/runtime/teams/side_name.gd")


class RLSeat:
	var player: RLSidePlayer
	## Null before the player found its side; may be freed.
	var side: Node
	## What the side last was: its behaviors, and its place among the sides.
	var behaviors: Array[RLBehavior] = []
	var place := 0


	func _init(player_: RLSidePlayer) -> void:
		player = player_


var _environment: RLEnvironment
var _seats: Array[RLSeat] = []
## The ids of the sides that were there before now.
var _known := {}
## The cores of the agents that are played, each with its player.
var _played := {}
var _have_played := {}


func _init(environment: RLEnvironment, players: Array[RLSidePlayer]) -> void:
	_environment = environment
	for player in players:
		_seats.append(RLSeat.new(player))


func has_played(player: RLSidePlayer) -> bool:
	return _have_played.has(player)


## Finds every player's side as it is now, and gives its agents to the player.
func cast() -> void:
	var agents_of := {}
	for agent in _environment.agents():
		var side := RL.side_of(agent)
		if not side.is_queued_for_deletion():
			agents_of.get_or_add(side, []).append(agent)
	_find_sides(agents_of)
	var played := {}
	for i in _seats.size():
		var seat := _seats[i]
		if not _is_there(seat, agents_of):
			continue
		for agent: Node in agents_of.get(seat.side, []):
			_give(agent.call(RLContract.RLAgentContract.CORE), seat.player, played)
	for core: RefCounted in _played:
		if not played.has(core):
			core.set_heuristic_override(false)
			core.set_model_override(null)
	_played = played


func _find_sides(agents_of: Dictionary) -> void:
	var free: Array[RLSeat] = []
	for seat in _seats:
		if not _is_there(seat, agents_of):
			free.append(seat)
	for seat: RLSeat in free.duplicate():
		for side: Node in agents_of:
			if SideName.of(side, _environment) == seat.player.side:
				seat.side = side
				free.erase(seat)
	free.sort_custom(func(a: RLSeat, b: RLSeat) -> bool: return a.place < b.place)
	for side: Node in agents_of:
		if _known.has(side.get_instance_id()) or _is_seated(side, free):
			continue
		for seat in free:
			if seat.behaviors == _behaviors_of(agents_of[side]) and not seat.behaviors.is_empty():
				seat.side = side
				free.erase(seat)
				break
	_known.clear()
	var place := 0
	for side: Node in agents_of:
		_known[side.get_instance_id()] = true
		for seat in _seats:
			if seat not in free and seat.side == side:
				seat.behaviors = _behaviors_of(agents_of[side])
				seat.place = place
		place += 1


func _is_seated(side: Node, free: Array[RLSeat]) -> bool:
	return _seats.any(func(seat: RLSeat) -> bool: return seat not in free and seat.side == side)


## A team stays a side while it has no agents; an agent stops being one when it leaves or joins a team.
func _is_there(seat: RLSeat, agents_of: Dictionary) -> bool:
	if not is_instance_valid(seat.side) or seat.side.is_queued_for_deletion():
		return false
	return agents_of.has(seat.side) or seat.side.has_method(RLContract.RLTeamContract.CORE) and _environment.is_ancestor_of(seat.side)


## A behavior the player has no model for keeps playing as it is set up (a scripted helper in the team).
func _give(core: RefCounted, player: RLSidePlayer, played: Dictionary) -> void:
	var behavior: RLBehavior = core.behavior()
	var model := player.model_for(behavior.get_display_name()) if behavior != null else null
	if model == null and not player.is_heuristic():
		return
	core.set_heuristic_override(player.is_heuristic())
	core.set_model_override(model)
	played[core] = player
	_have_played[player] = true


static func _behaviors_of(agents: Array) -> Array[RLBehavior]:
	var found: Array[RLBehavior] = []
	for agent: Node in agents:
		var behavior: RLBehavior = agent.call(RLContract.RLAgentContract.CORE).behavior()
		if behavior not in found:
			found.append(behavior)
	return found
