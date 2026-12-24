@tool
extends RefCounted
## Whether the scene a launch trains has an RLMultiProcess node: the Train menu offers the Workers submenu only then. The
## edited scene is read from its nodes, another training scene from its saved file. Preloaded, no class_name.

## The node's class name (mirrors GodotRL.MultiProcess.MultiProcessProperties.Class).
const NODE_CLASS := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd").RLProperties.CLASS


## True when the scene to train (the edited scene, or the one named under Training scene) has the node.
static func has_node(context: RLEditorContext) -> bool:
	var scene := context.scene_to_train()
	if scene.is_empty():
		return false
	if scene == context.edited_scene_path():
		return _in_tree(context.edited_scene_root())
	return _in_file(scene)


## The node of the scene to train when that is the edited scene, or null (a saved scene's settings are not read).
static func node_to_train(context: RLEditorContext) -> Node:
	return find_in_edited(context) if context.scene_to_train() == context.edited_scene_path() else null


## The node of the edited scene, or null (for selecting it in the Inspector).
static func find_in_edited(context: RLEditorContext) -> Node:
	return _find(context.edited_scene_root())


static func _in_tree(root: Node) -> bool:
	return _find(root) != null


static func _find(node: Node) -> Node:
	if node == null:
		return null
	if _is_node_script(node.get_script()):
		return node
	for child in node.get_children():
		var found := _find(child)
		if found != null:
			return found
	return null


static func _in_file(path: String) -> bool:
	var packed := load(path) as PackedScene if ResourceLoader.exists(path) else null
	if packed == null:
		return false
	var state := packed.get_state()
	for node in state.get_node_count():
		for property in state.get_node_property_count(node):
			if state.get_node_property_name(node, property) == &"script" \
					and _is_node_script(state.get_node_property_value(node, property)):
				return true
	return false


static func _is_node_script(script: Variant) -> bool:
	return script is Script and (script as Script).get_global_name() == NODE_CLASS
