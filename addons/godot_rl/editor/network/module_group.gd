@tool
extends RefCounted
## A module of a network as the view groups it: the nodes whose module path starts with its path ("torso" holds
## "torso.layers.0" and "torso.layers.1"), and the modules inside it. items holds both, in the order their first node
## comes in the graph. A group shows as one box while closed and as a frame around its items while open. The root group
## (path "") is the network. Preloaded, no class_name.

const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")

## Its module path in the network script; "" for the network itself.
var path := ""
## The ModuleGroups and NetworkNodes inside it, in graph order.
var items: Array = []
## The group it sits in; null for the root.
var parent: RefCounted


static func make(path_: String) -> RefCounted:
	var group: RefCounted = load("res://addons/godot_rl/editor/network/module_group.gd").new()
	group.path = path_
	return group


func is_root() -> bool:
	return parent == null


## Every node inside it, its modules' too, in graph order.
func nodes() -> Array[RLNetworkNode]:
	var found: Array[RLNetworkNode] = []
	for item: Variant in items:
		if item is RLNetworkNode:
			found.append(item)
		else:
			found.append_array(item.nodes())
	found.sort_custom(func(a: RLNetworkNode, b: RLNetworkNode) -> bool: return a.index < b.index)
	return found


## The path of `item` (a node or a module inside it) relative to this group: "layers.0" for "torso.layers.0" in "torso".
func label_of(item: Variant) -> String:
	var item_path: String = item.path
	return item_path if is_root() else item_path.trim_prefix(path + RLNetworkNode.PATH_SEPARATOR)


## Its own name in the module it sits in.
func label() -> String:
	return parent.label_of(self) if parent != null else ""


## The node whose output leaves the group: its last node.
func output() -> RLNetworkNode:
	var all := nodes()
	return all.back() if not all.is_empty() else null


## Trained values inside it; -1 while none of its nodes is known.
func parameters() -> int:
	var total := -1
	for node in nodes():
		if node.parameters >= 0:
			total = maxi(total, 0) + node.parameters
	return total


## Values of state its memory layers keep.
func state_size() -> int:
	var total := 0
	for node in nodes():
		total += node.state_size
	return total


## Added by the plugin as a whole (a head, the preprocessing).
func is_added() -> bool:
	return nodes().all(func(node: RLNetworkNode) -> bool: return node.is_added())


func is_memory() -> bool:
	return nodes().any(func(node: RLNetworkNode) -> bool: return node.is_memory())


## The node whose source says where the module was made: the first node that has one; null for none.
func source_node() -> RLNetworkNode:
	for node in nodes():
		if node.has_source():
			return node
	return null


## Whether `node` is inside it, at any depth.
func holds(node: RLNetworkNode) -> bool:
	return is_root() or node.path.begins_with(path + RLNetworkNode.PATH_SEPARATOR)


## The modules inside it that hold `node`, outermost first.
func groups_holding(node: RLNetworkNode) -> Array[RefCounted]:
	var found: Array[RefCounted] = []
	for item: Variant in items:
		if not item is RLNetworkNode and item.holds(node):
			found.append(item)
			found.append_array(item.groups_holding(node))
			break
	return found


## The modules inside it at any depth, outermost first.
func groups() -> Array[RefCounted]:
	var found: Array[RefCounted] = []
	for item: Variant in items:
		if not item is RLNetworkNode:
			found.append(item)
			found.append_array(item.groups())
	return found
