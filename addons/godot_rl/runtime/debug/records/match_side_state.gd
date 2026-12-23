@tool
extends RefCounted
## One side of the inspected agent's match: its name, what it does now and who plays it. Preloaded, no class_name.

const SidePlayerState := preload("res://addons/godot_rl/runtime/debug/records/side_player_state.gd")

enum Status { PLAYING, PAUSED, WAITS_FOR_TURN, SITS_OUT, DONE, JOINING }

var name := ""
var status := Status.PLAYING
var player := SidePlayerState.new()
