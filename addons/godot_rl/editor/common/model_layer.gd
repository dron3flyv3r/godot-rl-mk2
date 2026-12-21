@tool
extends RefCounted
## One node of a model's network as the model info shows it: its id, op and settings (units, activation, ...).
## Preloaded, no class_name.

## Graph node fields that are not settings.
const STRUCTURE := ["id", "op", "inputs", "weights"]

var id := ""
var op := ""
var settings := {}


static func of(node: Dictionary) -> RefCounted:
	var layer: RefCounted = load("res://addons/godot_rl/editor/common/model_layer.gd").new()
	layer.id = String(node.get("id", ""))
	layer.op = String(node.get("op", ""))
	for key in node:
		if not STRUCTURE.has(key):
			layer.settings[key] = node[key]
	return layer
