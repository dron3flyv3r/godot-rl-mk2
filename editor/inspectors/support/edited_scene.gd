@tool
extends RefCounted
## The scene the editor shows, as the Inspector sections read it: its root, and the nodes of a kind below it. Without an
## editor (headless tests) there is no scene unless the context's editor object is a stand-in that answers
## get_edited_scene_root(). Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")


## The root of the scene being edited, or null.
static func root(context: RLEditorContext) -> Node:
	if context == null or context.editor == null or not context.editor.has_method(&"get_edited_scene_root"):
		return null
	return context.editor.get_edited_scene_root()


## Every node under `from` (itself included) for which `matches` is true, in tree order.
static func nodes_where(from: Node, matches: Callable) -> Array[Node]:
	var found: Array[Node] = []
	if from == null:
		return found
	if matches.call(from):
		found.append(from)
	for child in from.get_children():
		found.append_array(nodes_where(child, matches))
	return found


## The agents below `from` (nodes that speak the agent protocol, of either language and of a game's own subclasses).
static func agents(from: Node) -> Array[Node]:
	return nodes_where(from, func(node: Node) -> bool: return is_agent(node))


static func is_agent(node: Node) -> bool:
	return node.has_method(Contract.Agent.CORE)


## The Academy below `from`, or null.
static func academy(from: Node) -> RLAcademy:
	var found := nodes_where(from, func(node: Node) -> bool: return node is RLAcademy)
	return found.front() as RLAcademy if not found.is_empty() else null


## The Academy of the scene `node` sits in: the edited scene's when the editor shows it, else the tree `node` hangs in.
static func academy_for(context: RLEditorContext, node: Node = null) -> RLAcademy:
	var scene_root := root(context)
	if scene_root == null and node != null:
		scene_root = top_of(node)
	return academy(scene_root)


static func top_of(node: Node) -> Node:
	var cursor := node
	while cursor.get_parent() != null:
		cursor = cursor.get_parent()
	return cursor
