@tool
extends RefCounted
## Finds the node a scene check's diagnostic names in the scene the editor shows. The check ran the scene as a game
## (/root/RLLauncher/<scene root>/..., or /root/<scene root>/... in a game the editor played), so the path from the
## scene root's own name on is the node's path in the edited scene. Nodes the game made while running are not in the
## edited scene: those are not found. Needs the editor; without one nothing is found. Preloaded, no class_name.

const DiagnosticOrigin := preload("res://addons/godot_rl/editor/launcher/check/diagnostic_origin.gd")


## The edited scene's node `diagnostic` names, or null.
static func find(context: RLEditorContext, diagnostic: RLDiagnostic) -> Node:
	var path := DiagnosticOrigin.node_path_of(diagnostic)
	if context.editor == null or path.is_empty():
		return null
	var root: Node = context.editor.get_edited_scene_root()
	if root == null:
		return null
	var names := path.split("/", false)
	var at := names.find(String(root.name))
	if at < 0:
		return null
	var below := "/".join(names.slice(at + 1))
	return root if below.is_empty() else root.get_node_or_null(NodePath(below))


## Selects `node` in the editor and shows it in the Inspector.
static func reveal(context: RLEditorContext, node: Node) -> void:
	if context.editor != null:
		context.editor.edit_node(node)
