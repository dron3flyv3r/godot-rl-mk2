@tool
extends RefCounted
## One entry of a network's rename map: the module path weights were saved under and the path that now holds them.
## Preloaded, no class_name.

var from := ""
var to := ""


static func make(from_: String, to_: String) -> RefCounted:
	var rename: RefCounted = load("res://addons/godot_rl/editor/network/network_rename.gd").new()
	rename.from = from_
	rename.to = to_
	return rename
