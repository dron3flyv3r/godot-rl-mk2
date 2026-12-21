@tool
extends RefCounted
## What the network view's side cards show: the network, the stream on screen, its modules and the selected layer (null
## for none).
## Preloaded, no class_name.

const NetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const NetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const ModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")

var document: NetworkDocument
var stream := ""
var node: NetworkNode
## The stream's modules, as the view groups them.
var modules: ModuleGroup


static func make(document_: NetworkDocument, stream_: String, node_: NetworkNode, modules_: ModuleGroup) -> RefCounted:
	var selection: RefCounted = load("res://addons/godot_rl/editor/network/network_selection.gd").new()
	selection.document = document_
	selection.stream = stream_
	selection.node = node_
	selection.modules = modules_
	return selection
