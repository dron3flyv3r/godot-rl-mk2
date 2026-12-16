@tool
extends RefCounted
## The agents the running game listed (the last RLAgentListReport): their entries, how the dock names them and which
## of them a node of the editor's scene tree or of the remote tree stands for. Preloaded, no class_name.

const AgentEntry := preload("res://addons/godot_rl/runtime/debug/records/agent_entry.gd")

const ROOT_PREFIX := "/root/"

var entries: Array[AgentEntry] = []


func update(report: RLAgentListReport) -> void:
	entries = report.agents.duplicate()


func clear() -> void:
	entries.clear()


func is_empty() -> bool:
	return entries.is_empty()


func paths() -> Array[NodePath]:
	var found: Array[NodePath] = []
	for entry in entries:
		found.append(entry.path)
	return found


func entry_of(path: NodePath) -> AgentEntry:
	for entry in entries:
		if entry.path == path:
			return entry
	return null


func has_path(path: NodePath) -> bool:
	return entry_of(path) != null


## How the dock names an agent: its path without the tree's root.
static func display_name(path: NodePath) -> String:
	return String(path).trim_prefix(ROOT_PREFIX)


## The listed agent a node of the edited scene stands for in the running game (the scene's root runs under /root with
## its own name); an empty path when it is none.
func path_of_edited_node(scene_root: Node, node: Node) -> NodePath:
	if scene_root == null or not (node == scene_root or scene_root.is_ancestor_of(node)):
		return NodePath()
	var tail := "/" + String(scene_root.name)
	if node != scene_root:
		tail += "/" + String(scene_root.get_path_to(node))
	var exact := NodePath(ROOT_PREFIX.trim_suffix("/") + tail)
	if has_path(exact):
		return exact
	for entry in entries:
		if String(entry.path).ends_with(tail):
			return entry.path
	return NodePath()

