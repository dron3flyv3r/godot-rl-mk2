@tool
extends RefCounted
## One box of the network view's drawing: an input, a layer node or a closed module, where it is drawn. Preloaded, no
## class_name.

const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")

var rect := Rect2()
## A NetworkNode or a closed ModuleGroup.
var item: Variant
## The module whose frame it is drawn in; the root for none.
var owner: RLModuleGroup


static func make(rect_: Rect2, item_: Variant, owner_: RLModuleGroup) -> RefCounted:
	var box: RefCounted = load("res://addons/godot_rl/editor/network/layout_box.gd").new()
	box.rect = rect_
	box.item = item_
	box.owner = owner_
	return box


func is_group() -> bool:
	return item is RLModuleGroup


func node() -> RLNetworkNode:
	return item as RLNetworkNode


func group() -> RLModuleGroup:
	return item as RLModuleGroup


## Its name as the module it is drawn in calls it ("layers.0" inside "torso").
func label() -> String:
	return owner.label_of(item)
