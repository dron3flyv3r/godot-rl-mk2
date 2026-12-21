@tool
extends RefCounted
## One box of the network view's drawing: an input, a layer node or a closed module, where it is drawn. Preloaded, no
## class_name.

const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const ModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")

var rect := Rect2()
## A NetworkNode or a closed ModuleGroup.
var item: Variant
## The module whose frame it is drawn in; the root for none.
var owner: ModuleGroup


static func make(rect_: Rect2, item_: Variant, owner_: ModuleGroup) -> RefCounted:
	var box: RefCounted = load("res://addons/godot_rl/editor/network/layout_box.gd").new()
	box.rect = rect_
	box.item = item_
	box.owner = owner_
	return box


func is_group() -> bool:
	return item is ModuleGroup


func node() -> NetworkNode:
	return item as NetworkNode


func group() -> ModuleGroup:
	return item as ModuleGroup


## Its name as the module it is drawn in calls it ("layers.0" inside "torso").
func label() -> String:
	return owner.label_of(item)
