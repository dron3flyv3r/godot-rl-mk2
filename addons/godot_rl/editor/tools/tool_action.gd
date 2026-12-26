@tool
extends RefCounted
## One button of an open tool. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")

var name := ""
var label := ""


static func of(form: Dictionary) -> RefCounted:
	var action: RefCounted = load("res://addons/godot_rl/editor/tools/tool_action.gd").new()
	action.name = form[Keys.RLPage.NAME]
	action.label = form.get(Keys.RLPage.LABEL, action.name)
	return action
