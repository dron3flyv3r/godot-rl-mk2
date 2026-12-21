@tool
extends RefCounted
## The frame of an open module in the network view's drawing: its rect and the header strip at its top that closes it.
## Preloaded, no class_name.

const ModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")

var rect := Rect2()
var group: ModuleGroup
var header_height := 0.0


static func make(rect_: Rect2, group_: ModuleGroup, header_height_: float) -> RefCounted:
	var frame: RefCounted = load("res://addons/godot_rl/editor/network/layout_frame.gd").new()
	frame.rect = rect_
	frame.group = group_
	frame.header_height = header_height_
	return frame


func header_rect() -> Rect2:
	return Rect2(rect.position, Vector2(rect.size.x, header_height))
