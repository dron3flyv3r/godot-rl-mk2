@tool
extends RefCounted
## What the network view's side cards show: the network, the stream on screen, its modules and the selected layer (null
## for none).
## Preloaded, no class_name.

const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")

var document: RLNetworkDocument
var stream := ""
var node: RLNetworkNode
## The stream's modules, as the view groups them.
var modules: RLModuleGroup


static func make(document_: RLNetworkDocument, stream_: String, node_: RLNetworkNode, modules_: RLModuleGroup) -> RefCounted:
	var selection: RefCounted = load("res://addons/godot_rl/editor/network/network_selection.gd").new()
	selection.document = document_
	selection.stream = stream_
	selection.node = node_
	selection.modules = modules_
	return selection
