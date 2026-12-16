@tool
extends RefCounted
## One box of a model's network summary: its text ("linear 64 · tanh"), what hovering it explains, and whether it is an
## output (an action branch's head). Preloaded, no class_name.

var text := ""
var tooltip := ""
var is_output := false


static func make(text_: String, tooltip_ := "", is_output_ := false) -> RefCounted:
	var chip: RefCounted = load("res://addons/godot_rl/editor/models/network_chip.gd").new()
	chip.text = text_
	chip.tooltip = tooltip_
	chip.is_output = is_output_
	return chip
