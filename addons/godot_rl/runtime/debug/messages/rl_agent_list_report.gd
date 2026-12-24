@tool
class_name RLAgentListReport
extends RLDebugReport
## Every agent of the game, sent when agents come or go and when the editor asks (RLListAgentsCommand).

const RLAgentEntry := preload("res://addons/godot_rl/runtime/debug/records/agent_entry.gd")

var agents: Array[RLAgentEntry] = []
var _version := -1


func id() -> StringName:
	return &"agent_list"


func every_msec() -> int:
	return 1000


func collect(link: RLGameLink) -> bool:
	if link.agents_version() == _version:
		return false
	_version = link.agents_version()
	fill(link)
	return true


func fill(link: RLGameLink) -> void:
	agents.clear()
	for agent in link.agents():
		agents.append(RLAgentEntry.of(agent))
