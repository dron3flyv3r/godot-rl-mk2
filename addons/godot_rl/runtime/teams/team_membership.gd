extends RefCounted
## Which team one agent plays for: the team it was assigned to, else the nearest one above it in the tree. Keeps the
## team's member list in step while the agent enters and leaves the tree. Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

var _team: Node
## A game assigned the team (null: none), so the tree no longer decides.
var _is_assigned := false


func team() -> Node:
	return _team if is_instance_valid(_team) else null


func entered_tree(agent: Node) -> void:
	if not _is_assigned:
		_team = RL._nearest_team(agent)
	if team() != null:
		_team.call(RLContract.RLTeamContract.CORE).member_entered(agent)


func exited_tree(agent: Node) -> void:
	if team() != null:
		_team.call(RLContract.RLTeamContract.CORE).member_exited(agent)


func assign(agent: Node, next: Node) -> void:
	if agent.is_inside_tree():
		exited_tree(agent)
	_is_assigned = true
	_team = next
	if agent.is_inside_tree():
		entered_tree(agent)
