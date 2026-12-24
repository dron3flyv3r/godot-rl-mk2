@tool
extends RefCounted
## The match the inspected agent is in: its own side, whose turn it is and the other sides. Preloaded, no class_name.

const RLMatchSideState := preload("res://addons/godot_rl/runtime/debug/records/match_side_state.gd")

## False for an agent whose environment has no second side.
var exists := false
## The agent's side; its status is the agent's own.
var side := RLMatchSideState.new()
## The side or player whose turn it is; empty without an RLTurnOrder.
var turn := ""
var others: Array[RLMatchSideState] = []
