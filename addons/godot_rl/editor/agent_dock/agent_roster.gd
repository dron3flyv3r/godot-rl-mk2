@tool
extends RefCounted
## The agents the running game listed (the last RLAgentListReport): their entries, how the dock names them and which
## of them a node of the editor's scene tree or of the remote tree stands for. Preloaded, no class_name.

const RLAgentEntry := preload("res://addons/godot_rl/runtime/debug/records/agent_entry.gd")

const ROOT_PREFIX := "/root/"
## A name keeps at least this many of its path's last nodes (the agent and its parent: "Arena/Player").
const MIN_NAME_NODES := 2

var entries: Array[RLAgentEntry] = []
## How many leading nodes every listed path shares (the tree's root, a launcher's wrapper, the scene root ...).
var _shared_nodes := 0


func update(report: RLAgentListReport) -> void:
	entries = report.agents.duplicate()
	_shared_nodes = _shared_prefix()


func clear() -> void:
	entries.clear()
	_shared_nodes = 0


func is_empty() -> bool:
	return entries.is_empty()


func paths() -> Array[NodePath]:
	var found: Array[NodePath] = []
	for entry in entries:
		found.append(entry.path)
	return found


func entry_of(path: NodePath) -> RLAgentEntry:
	for entry in entries:
		if entry.path == path:
			return entry
	return null


func has_path(path: NodePath) -> bool:
	return entry_of(path) != null


## How the dock names an agent: its path from below what every listed agent's path shares, so the part that tells the
## agents apart comes first ("Arena0/Agent", not "RLLauncher/Training/Arenas/Arena0/Agent"); never fewer than
## MIN_NAME_NODES nodes.
func display_name(path: NodePath) -> String:
	var nodes := _nodes_of(path)
	var start := clampi(_shared_nodes, 0, maxi(nodes.size() - MIN_NAME_NODES, 0))
	return "/".join(nodes.slice(start))


func _shared_prefix() -> int:
	if entries.is_empty():
		return 0
	var first := _nodes_of(entries[0].path)
	var shared := first.size()
	for entry in entries:
		var nodes := _nodes_of(entry.path)
		shared = mini(shared, nodes.size())
		for i in shared:
			if nodes[i] != first[i]:
				shared = i
				break
	return shared


static func _nodes_of(path: NodePath) -> PackedStringArray:
	return String(path).trim_prefix("/").split("/", false)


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

