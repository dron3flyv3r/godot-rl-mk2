@tool
extends RefCounted
## One side of the inspected agent's match: its name, what it does now and who plays it. Preloaded, no class_name.

const RLSidePlayerState := preload("res://addons/godot_rl/runtime/debug/records/side_player_state.gd")

enum RLStatus { PLAYING, PAUSED, WAITS_FOR_TURN, SITS_OUT, DONE, JOINING }

var name := ""
var status := RLStatus.PLAYING
var player := RLSidePlayerState.new()
