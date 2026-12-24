@tool
extends RefCounted
## One agent in the agent list: where it is, its behavior's name and mode (RLBehavior.BehaviorMode; no behavior: the
## agent plays its heuristic). Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

var path := NodePath()
var behavior := ""
var has_behavior := false
var mode := 0


static func of(agent: Node) -> RefCounted:
	var entry: RefCounted = load("res://addons/godot_rl/runtime/debug/records/agent_entry.gd").new()
	entry.path = agent.get_path()
	var behavior_: RLBehavior = agent.call(RLContract.RLAgentContract.CORE).behavior()
	entry.has_behavior = behavior_ != null
	if behavior_ != null:
		entry.behavior = behavior_.get_display_name()
		entry.mode = behavior_.mode
	return entry
