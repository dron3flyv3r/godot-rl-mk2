extends RefCounted
## The core every RLTeam leaf returns from _rl_team(): its members, its size limit and the team reward. Preloaded, no
## class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")

## Error: More members of a team want to play than its Max Size allows, so the last ones sit out.
## Fix: Raise Max Size on the RLTeam (0 means no limit), or keep the extra members out with sit_out() until there is room.
const FULL := &"team.full"
## Warning: A team was paid a reward while none of its members played, so nobody got it.
## Fix: Pay a team while at least one of its members plays, and before you end the match.
const REWARD_TO_NOBODY := &"team.reward_to_nobody"

const NO_LIMIT := 0

## Written by the leaf's export.
var max_size := NO_LIMIT

var _team: Node
var _members: Array[Node] = []


func _init(team_: Node) -> void:
	_team = team_
	_team.tree_exiting.connect(_leaves_the_game)


func member_entered(agent: Node) -> void:
	if not _members.has(agent):
		_members.append(agent)


func member_exited(agent: Node) -> void:
	_members.erase(agent)


func add_member(node: Node) -> void:
	_assign(node, _team)


func remove_member(node: Node) -> void:
	if RL.team_of(node) == _team:
		_assign(node, null)


func members() -> Array[Node]:
	return _members.duplicate()


func members_in_match() -> Array[Node]:
	var playing: Array[Node] = []
	for member in _members:
		if _core_of(member).is_in_match():
			playing.append(member)
	return playing


func is_empty() -> bool:
	for member in _members:
		if _core_of(member).is_in_match():
			return false
	return true


## Whether one more member may begin an episode; reports the first time one may not.
func has_room() -> bool:
	if max_size == NO_LIMIT:
		return true
	var playing := 0
	for member in _members:
		if _core_of(member).is_in_episode():
			playing += 1
	if playing < max_size:
		return true
	RLLog.error_once(FULL, "The team already has %d members playing." % max_size, _path())
	return false


func add_reward(amount: float, source: RLRewardSource) -> void:
	var paid := false
	for member in _members:
		var core := _core_of(member)
		if core.is_in_episode():
			core.add_reward(amount, source)
			paid = true
	if not paid:
		RLLog.warn_once(REWARD_TO_NOBODY, "No member of the team plays, so its reward is lost.", _path())
		return
	var stepper := AgentStepper.current()
	if stepper != null:
		stepper.queue_team_reward(_team, amount)


func _leaves_the_game() -> void:
	var stepper := AgentStepper.current()
	if stepper != null:
		stepper.queue_team_over(_team.get_instance_id())


func _assign(node: Node, team: Node) -> void:
	var agent := RL.agent_of(node)
	if agent != null:
		_core_of(agent).assign_team(team)


func _path() -> String:
	return str(_team.get_path()) if _team.is_inside_tree() else String(_team.name)


static func _core_of(agent: Node) -> RefCounted:
	return agent.call(RLContract.RLAgentContract.CORE)
