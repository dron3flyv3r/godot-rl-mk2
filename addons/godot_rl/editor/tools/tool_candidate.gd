@tool
extends RefCounted
## One thing an input or an option can be set to. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")

## What C# knows it by.
var key := ""
var label := ""


static func of(form: Dictionary) -> RefCounted:
	var candidate: RefCounted = load("res://addons/godot_rl/editor/tools/tool_candidate.gd").new()
	candidate.key = form[Keys.RLPage.KEY]
	candidate.label = form.get(Keys.RLPage.LABEL, candidate.key)
	return candidate
