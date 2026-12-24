@tool
extends RefCounted
## Groups a network's nodes into modules by their module paths: "eyes.layers.0" .. "eyes.layers.4" make the module
## "eyes". A module that holds only one module takes its items ("torso" with only "torso.layers" inside shows "layers.0"
## and "layers.1"), and a module that holds only one node is that node. Inputs sit in the root. Preloaded, no class_name.

const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")
const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")


static func of(nodes: Array[RLNetworkNode]) -> RLModuleGroup:
	var root: RLModuleGroup = RLModuleGroup.make("")
	var groups := {}
	for node in nodes:
		var parent := root
		if not node.is_input():
			for module_path in node.module_paths():
				parent = _child_group(parent, module_path, groups)
		parent.items.append(node)
	_compact(root)
	return root


static func _child_group(parent: RLModuleGroup, path: String, groups: Dictionary) -> RLModuleGroup:
	if not groups.has(path):
		var group: RLModuleGroup = RLModuleGroup.make(path)
		group.parent = parent
		parent.items.append(group)
		groups[path] = group
	return groups[path]


static func _compact(group: RLModuleGroup) -> void:
	for item: Variant in group.items:
		if item is RLModuleGroup:
			_compact(item)
	if not group.is_root() and group.items.size() == 1 and group.items[0] is RLModuleGroup:
		var only: RLModuleGroup = group.items[0]
		group.items = only.items
		for item: Variant in group.items:
			if item is RLModuleGroup:
				item.parent = group
	for i in group.items.size():
		var item: Variant = group.items[i]
		if item is RLModuleGroup and item.items.size() == 1 and item.items[0] is RLNetworkNode:
			group.items[i] = item.items[0]
