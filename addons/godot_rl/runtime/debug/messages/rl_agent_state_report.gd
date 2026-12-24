@tool
class_name RLAgentStateReport
extends RLDebugReport
## What the inspected agent (RLInspectAgentCommand) sees and does: its episode, the reward of its last step and of
## the episode by source, its observation (each value as given, its declared range and what the policy got), its
## chosen action and its mask. Ten times a second while an agent is inspected.

const RLAgentState := preload("res://addons/godot_rl/runtime/debug/records/agent_state.gd")

var state := RLAgentState.new()


func id() -> StringName:
	return &"agent_state"


func every_msec() -> int:
	return 100


func collect(link: RLGameLink) -> bool:
	return link.watch.fill(state, link)
