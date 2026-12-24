class_name RLTurnOrder
extends Node
## Whose turn it is, for games played in turns. Put it under the `RLEnvironment`. It asks one player at a time to decide, and
## passes over everyone who is done or sits out.
##
## A turn lasts until `end_turn()`. Its players need **Decision Mode** set to **On Request**.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const PhysicsTicks := preload("res://addons/godot_rl/runtime/agents/physics_ticks.gd")

## Error: An RLTurnOrder is not under an RLEnvironment, so it has no match whose turns it could order.
## Fix: Put the RLTurnOrder under the environment whose agents take turns.
const NO_ENVIRONMENT := &"turn.no_environment"
## Warning: An agent in a turn order decides at a steady rate, so it also plays during the turns of others.
## Fix: Set Decision Mode to On Request on the agent's behavior.
const NOT_ON_REQUEST := &"turn.not_on_request"
## Warning: Nobody has moved for a minute of game time in a turn, so the game may be waiting for a turn that never ends.
## Fix: Call end_turn() once the player has moved. While a person thinks, pause() their agent and resume() it for the move.
const NEVER_ENDS := &"turn.never_ends"

const SECONDS_OF_A_LONG_TURN := 60.0

## A turn begins. `who` is a player: an agent, or a team whose members all decide in this turn.
##
## Emitted before the player is asked to decide, so `pause()` here gives a person time to choose.
signal turn_started(who: Node)

## Who takes turns, in this order: agents, their bodies or teams. Empty: every side of the environment, in scene order. A
## team takes its turn together.
@export var players: Array[Node] = []

var _environment: RLEnvironment
## The player whose turn it is, or was last.
var _chosen: Node
## Chosen, but with an agent between two episodes: the turn starts once all of them play.
var _is_waiting := false
## The agents that decide in this turn.
var _asked: Array[Node] = []
## One of them has answered.
var _has_moved := false
## Those before the chosen player in the order, to find its place when it is freed.
var _ahead: Array[Node] = []
var _is_turn_over := false
## Since the last decision of the turn.
var _ticks_without_a_move := 0


# After the agents have acted, so a move and the change of turn fall in one tick.
func _init() -> void:
	process_physics_priority = AgentStepper.PRIORITY + 1


## Notifications, so a subclass's own _ready() or _physics_process() cannot switch the turns off.
func _notification(what: int) -> void:
	match what:
		NOTIFICATION_ENTER_TREE:
			_enter(RL.environment_of(self))
		NOTIFICATION_EXIT_TREE:
			if _environment != null:
				_environment.match_ended.disconnect(_on_match_ended)
		NOTIFICATION_INTERNAL_PHYSICS_PROCESS:
			_tick()


## The player whose turn it is; null between matches and when nobody can play.
func current_player() -> Node:
	return _chosen_or_null() if _is_waiting or not _asked.is_empty() else null


## The turn is over: the next player is asked in the next physics tick, and one that has not decided yet no longer does. Call it
## in `turn_started` to pass.
func end_turn() -> void:
	_is_turn_over = true
	_take_back_the_question()


# docs: hook
## Who comes after `current`. Override it for another order. `current` is null at the start of a match, and when the player
## who had the turn is gone.
##
## Return a player that cannot play, and you are asked again in the next tick with that one as `current`; null means nobody has
## the turn. You are not asked while nobody can play.
func _next_turn(current: Node) -> Node:
	return player_after(current)


## The next one in the order that can play, starting again after the last. For null: the first one, or the one behind a player
## that is gone. When nobody else can play, it is `current` again. Null when nobody can.
func player_after(current: Node) -> Node:
	var order := _order()
	var found := order.find(current) if current != null else -1
	var first := found + 1 if found >= 0 else _ahead.filter(func(node: Variant) -> bool: return is_instance_valid(node) and order.has(node)).size()
	for i in order.size():
		var candidate := order[(first + i) % order.size()]
		if _can_play(candidate):
			return candidate
	return null


func _enter(environment: RLEnvironment) -> void:
	if environment != _environment:
		_forget_turns()
	_environment = environment
	if _environment == null:
		RLLog.error_once(NO_ENVIRONMENT, "The turn order is not under an RLEnvironment.", str(get_path()))
		return
	_environment.match_ended.connect(_on_match_ended)
	set_physics_process_internal(true)


func _take_back_the_question() -> void:
	for agent in _asked:
		if is_instance_valid(agent):
			_core_of(agent).withdraw_request()


func _on_match_ended(_result: RLMatchResult) -> void:
	_forget_turns()


func _forget_turns() -> void:
	_chosen = null
	_is_waiting = false
	_asked.clear()
	_ahead.clear()


func _tick() -> void:
	if _environment == null or not _environment._is_running():
		return
	_has_moved = _has_moved or _asked.any(_has_answered)
	if _is_turn_over or not _goes_on():
		_choose()
	elif not _has_moved and not _asked.any(_is_still_asked):
		_wait_for_the_chosen()
	if _is_waiting:
		_start_once_all_play()
	else:
		_notice_a_long_turn()


## A player that has not moved keeps its turn as long as it has an agent in the match, also another one than was asked.
func _goes_on() -> bool:
	return _asked.any(_is_in_match) or not _has_moved and _can_play(_chosen_or_null())


func _choose() -> void:
	_is_turn_over = false
	_wait_for_the_chosen()
	_is_waiting = false
	var order := _order()
	if not order.any(_can_play):
		return
	var who := _next_turn(_chosen_or_null())
	if who == null:
		return
	_chosen = who
	_ahead = order.slice(0, maxi(order.find(who), 0))
	_is_waiting = _can_play(who)


func _wait_for_the_chosen() -> void:
	_take_back_the_question()
	_asked.clear()
	_has_moved = false
	_is_waiting = true


func _start_once_all_play() -> void:
	var agents := _agents_of(_chosen)
	if not agents.all(func(agent: Node) -> bool: return _core_of(agent).is_playing()):
		return
	_asked = agents
	_is_waiting = false
	_ticks_without_a_move = 0
	turn_started.emit(_chosen)
	if _is_turn_over:
		return
	for agent in _asked:
		if is_instance_valid(agent):
			_ask(agent)


func _ask(agent: Node) -> void:
	var core := _core_of(agent)
	if not core.decides_on_request():
		RLLog.warn_once(NOT_ON_REQUEST, "The agent takes turns but decides at a steady rate.", str(agent.get_path()))
	core.request_decision()


## A turn of many moves is no long turn, nor is one in which a person thinks.
func _notice_a_long_turn() -> void:
	_ticks_without_a_move = 0 if _asked.is_empty() or _asked.any(_is_about_to_move) else _ticks_without_a_move + 1
	if _ticks_without_a_move >= PhysicsTicks.in_seconds(SECONDS_OF_A_LONG_TURN):
		RLLog.warn_once(NEVER_ENDS, "The turn of %s goes on and on." % _chosen.name, str(get_path()))


func _chosen_or_null() -> Node:
	return _chosen if is_instance_valid(_chosen) else null


func _order() -> Array[Node]:
	if not players.is_empty():
		return players.filter(is_instance_valid)
	var sides: Array[Node] = []
	for agent in _environment.agents():
		var side := RL.side_of(agent)
		if not sides.has(side):
			sides.append(side)
	return sides


func _can_play(player: Node) -> bool:
	return not _agents_of(player).is_empty()


## The player's agents in the match, also those between two episodes. A body may have one for each role.
func _agents_of(player: Node) -> Array[Node]:
	var agents: Array[Node] = []
	if player == null:
		return agents
	if player.has_method(RLContract.RLTeamContract.CORE):
		agents.assign(player.call(RLContract.RLTeamContract.CORE).members_in_match())
		return agents
	for agent in _environment.agents():
		if (agent == player or agent.get_parent() == player) and _is_in_match(agent):
			agents.append(agent)
	return agents


static func _is_in_match(agent: Variant) -> bool:
	return is_instance_valid(agent) and _core_of(agent).is_in_match()


static func _is_still_asked(agent: Variant) -> bool:
	return _is_in_match(agent) and _core_of(agent).is_asked()


static func _has_answered(agent: Variant) -> bool:
	return is_instance_valid(agent) and not _core_of(agent).is_asked() and _core_of(agent).episode_steps() > 0


static func _is_about_to_move(agent: Variant) -> bool:
	return is_instance_valid(agent) and (_core_of(agent).is_paused() or _core_of(agent).is_asked())


static func _core_of(agent: Node) -> RefCounted:
	return agent.call(RLContract.RLAgentContract.CORE)
