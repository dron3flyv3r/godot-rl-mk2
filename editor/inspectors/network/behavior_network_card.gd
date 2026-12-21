@tool
extends MarginContainer
## The Inspector's card of a behavior's network: a NetworkBrief of what its preview source traced, made again whenever
## the behavior or its network resource says it changed, and Show network, which opens the whole network in a window
## with the layer a problem names selected. Preloaded, no class_name.

const NetworkBrief := preload("res://addons/godot_rl/editor/network/network_brief.gd")
const NetworkDialog := preload("res://addons/godot_rl/editor/network/network_dialog.gd")
const NetworkPreviewSource := preload("res://addons/godot_rl/editor/network/previews/network_preview_source.gd")

const NOT_TRACED := "The network shows here once the editor can trace it from the observations the scene's agents declare."

var brief: NetworkBrief
var behavior: RLBehavior
var source: NetworkPreviewSource
## The dialog Show network opened last; null before.
var dialog: AcceptDialog

var _context: RLEditorContext
var _watched: Array[Resource] = []


func _init(context: RLEditorContext, behavior_: RLBehavior, source_: NetworkPreviewSource) -> void:
	_context = context
	behavior = behavior_
	source = source_
	brief = NetworkBrief.new(context)
	brief.show_requested.connect(show_network)
	add_child(brief)
	refresh()


## Traces the network again and shows it.
func refresh() -> void:
	brief.show_document(source.preview(behavior, _context), NOT_TRACED)
	_watch()


func show_network() -> void:
	if brief.document != null:
		dialog = NetworkDialog.open(_context, brief.document)


func _watch() -> void:
	var next: Array[Resource] = [behavior]
	if behavior.network != null:
		next.append(behavior.network)
	for resource in _watched:
		if not next.has(resource) and resource.changed.is_connected(refresh):
			resource.changed.disconnect(refresh)
	for resource in next:
		if not resource.changed.is_connected(refresh):
			resource.changed.connect(refresh)
	_watched = next


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		for resource in _watched:
			if is_instance_valid(resource) and resource.changed.is_connected(refresh):
				resource.changed.disconnect(refresh)
