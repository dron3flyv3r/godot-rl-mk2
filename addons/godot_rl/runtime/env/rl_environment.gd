class_name RLEnvironment
extends Node
## An arena and its matches: a match runs from one reset to the next. Agents under it reach it through RL; it resets before
## its agents' curriculum draws and _on_episode_begin().

## An agent's episode ended, before the reset. Emitted once for each agent.
signal agent_episode_ended(agent: Node, summary: RLEpisodeSummary)
## A match begins: `_on_reset()` has run, and its agents begin right after this.
signal match_started
## The match is over, before the reset. A match in which nobody called one of the `end_match` functions is a draw.
signal match_ended(result: RLMatchResult)

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const PhysicsTicks := preload("res://addons/godot_rl/runtime/agents/physics_ticks.gd")

## Error: A match was ended for a node that is no side of it: not a team, an agent or an agent's body under this
## environment.
## Fix: Pass the winner's RLTeam, its agent or the body the agent sits under. Without a winner, call end_match_draw().
const UNKNOWN_SIDE := &"match.unknown_side"
## Warning: Every agent of a match has been sitting out for a minute, so nothing happens and nothing is learned.
## Fix: Bring an agent in with join_match(), or end the match with end_match() or end_episode_all(), so the game resets.
const NOBODY_PLAYS := &"match.nobody_plays"

const SECONDS_WITH_NOBODY := 60.0

var _agents: Array[Node] = []
var _checked_tick := -1
var _reset_tick := -1
var _resets := 0
## The game ended the match: agents finish, nobody joins, the reset follows.
var _is_ending := false
## What the game said about the match; null before it did.
var _result: RLMatchResult
var _ticks_with_nobody := 0
## Instance ids of the teams an agent decided for in this match, also of those all members left since.
var _teams_in_match := {}
## Instance ids of the sides that played in this match, noted as their agents begin: an agent may change sides or be freed.
var _sides_in_match: Dictionary[int, bool] = {}


## Put the game back to its start here. Runs before every match, the first one too, once every agent that plays has ended.
## Its agents run _on_episode_begin() after it.
##
## Called in the begin phase, before any of its agents draws parameters. An agent that ends alone in a multi-agent arena
## waits for the others (it begins with them); a single-agent arena resets with each episode of its agent.
func _on_reset() -> void:
	pass


## How many times the environment has reset: 1 during the first episode.
##
## Every agent that begins after one reset reads the same index,
## so a curriculum that draws once per arena reset (a whole-arena scope) tells a sibling of the same
## reset from a new reset. The param provider gets the environment with each agent's draw.
func reset_index() -> int:
	return _resets


## Ends the match with one winner: a team, an agent or an agent's body. Its agents that still play get SUCCESS, all others
## FAILURE. The reset follows at the end of this physics tick.
##
## An agent keeps the first result it was given. Results are labels, not rewards.
func end_match(winner: Node) -> void:
	var result := RLMatchResult.new()
	if _is_side(winner):
		result.place(winner, RLMatchResult.FIRST)
	_end_with(result)


## Ends the match without a winner: every agent that still plays gets DRAW, and those that ended keep their result.
func end_match_draw() -> void:
	_end_with(RLMatchResult.new())


## Ends the match with a rank for each side, for more than two sides. Rank 1 gets SUCCESS, all others FAILURE; sides you
## leave out come last.
func end_match_ranked(result: RLMatchResult) -> void:
	for side in result.sides():
		if not _is_side(side):
			result = RLMatchResult.new()
			break
	_end_with(result)


## Ends the episode of every agent under the environment at the end of this physics tick; one reset follows. It says nothing
## about who won.
func end_episode_all(result: RL.EpisodeResult = RL.EpisodeResult.NONE) -> void:
	for agent in _agents:
		_core_of(agent).end_episode(result)
	_is_ending = _is_running()


## The agents under this environment, in the order they entered the tree.
func agents() -> Array[Node]:
	return _agents


## The agent runtime: an agent under this arena entered the tree.
func _agent_entered(agent: Node) -> void:
	if not _agents.has(agent):
		_agents.append(agent)


func _agent_exited(agent: Node) -> void:
	_agents.erase(agent)


## The agent runtime, asked in the begin phase for every agent that does not play. The first one asked in a tick finds out
## whether the match is over and resets then. An agent waiting for the match begins after a reset; a joining one begins in
## the running match.
func _may_begin(core: RefCounted) -> bool:
	var tick: int = AgentStepper.current().ticks
	if _checked_tick != tick:
		_checked_tick = tick
		if _is_over():
			_reset(tick)
	if core.is_joining():
		return _is_running() and not _is_ending
	return _reset_tick == tick


## Over when nobody plays and somebody waits, or the game ended it. The first match starts whoever is there.
func _is_over() -> bool:
	var plays := false
	var joins := false
	var waits := false
	for agent in _agents:
		var core := _core_of(agent)
		plays = plays or core.is_in_episode()
		joins = joins or core.is_joining()
		waits = waits or core.awaits_begin()
	if plays:
		if _is_ending:
			_end_the_rest()
		return false
	_notice_when_nobody_is_left(joins or waits)
	return _is_ending or not _is_running() or (waits and not joins)


## An agent that began after the match was ended ends too.
func _end_the_rest() -> void:
	for agent in _agents:
		if _core_of(agent).is_in_episode():
			_core_of(agent).interrupt()


func _notice_when_nobody_is_left(somebody_is_left: bool) -> void:
	_ticks_with_nobody = 0 if somebody_is_left else _ticks_with_nobody + 1
	if _ticks_with_nobody >= PhysicsTicks.in_seconds(SECONDS_WITH_NOBODY):
		RLLog.warn_once(NOBODY_PLAYS, "Every agent of the match sits out.", str(get_path()))


func _is_running() -> bool:
	return _resets > 0


## What the game told an agent before the first match (sit_out(), join_match()) holds for that match. A match cannot be
## ended by its own _on_reset(): nobody plays yet.
func _reset(tick: int) -> void:
	var was_decided := _result != null
	if _is_running():
		_announce_result()
		_tell_teams_it_is_over()
		for agent in _agents:
			_core_of(agent).reset_for_match()
	_sides_in_match.clear()
	_ticks_with_nobody = 0
	_reset_tick = tick
	_resets += 1
	_on_reset()
	match_started.emit()
	AgentStepper.current().queue_match(self, _result, was_decided)
	_is_ending = false
	_result = null


func _announce_result() -> void:
	if _result == null:
		_result = RLMatchResult.new()
		_result._draw(_sides_in_match.keys())
	match_ended.emit(_result)


## The agent runtime: an agent begins an episode for `side`.
func _side_plays(side: Node) -> void:
	_sides_in_match[side.get_instance_id()] = true


## The agent runtime: an agent decides for `team` (null: for itself).
func _team_decides(team: Node) -> void:
	if team != null:
		_teams_in_match[team.get_instance_id()] = true
		_side_plays(team)


func _tell_teams_it_is_over() -> void:
	for team_id: int in _teams_in_match:
		AgentStepper.current().queue_team_over(team_id)
	_teams_in_match.clear()


func _end_with(result: RLMatchResult) -> void:
	if not _is_running() or _result != null:
		return
	var sides := _sides_in_match.keys()
	if result._is_empty():
		result._draw(sides)
	else:
		result._place_the_rest(sides)
	_result = result
	for agent in _agents:
		if _core_of(agent).is_in_episode():
			_core_of(agent).end_episode(result._result_for(RL.side_of(agent)))
	_is_ending = true


func _is_side(node: Node) -> bool:
	var side := RL.side_of(node)
	if side != null and RL.environment_of(side) == self:
		return true
	RLLog.error_once(UNKNOWN_SIDE, "%s is no team and no agent of this environment; the match ends as a draw." % node,
			str(get_path()))
	return false


## The agent runtime's stepper, as a match begins: the agents that are there to stay, whether they play yet or not.
func _agents_of_the_match() -> Array[Node]:
	return _agents.filter(func(agent: Node) -> bool: return not _is_leaving(agent))


func _is_leaving(agent: Node) -> bool:
	var node := agent
	while node != null and node != self:
		if node.is_queued_for_deletion():
			return true
		node = node.get_parent()
	return false


func _agent_episode_ended(agent: Node, summary: RLEpisodeSummary) -> void:
	agent_episode_ended.emit(agent, summary)


static func _core_of(agent: Node) -> RefCounted:
	return agent.call(RLContract.RLAgentContract.CORE)
