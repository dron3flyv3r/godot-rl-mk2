@tool
extends MarginContainer
## The Inspector's card of a behavior's network: a NetworkBrief of what its preview source traced, and Show network,
## which opens the whole network in a window with the layer a problem names selected. It traces once it is shown (a
## card Godot makes and drops unseen never traces), then again shortly after the project is edited (any Inspector
## edit, of the behavior, its network or a nested field, an undo, a script saved) or the behavior or its network says
## it changed; a burst of edits traces once. Preloaded, no class_name.

const RLNetworkBrief := preload("res://addons/godot_rl/editor/network/network_brief.gd")
const NetworkDialog := preload("res://addons/godot_rl/editor/network/network_dialog.gd")
const RLNetworkPreviewSource := preload("res://addons/godot_rl/editor/network/previews/network_preview_source.gd")
const RLDebounce := preload("res://addons/godot_rl/editor/common/debounce.gd")

const NOT_TRACED := "The network shows here once the editor can trace it from the observations the scene's agents declare."
## How long after the last edit the card traces again.
const RETRACE_SECONDS := 0.2

var brief: RLNetworkBrief
var behavior: RLBehavior
var source: RLNetworkPreviewSource
## The dialog Show network opened last; null before.
var dialog: AcceptDialog
## Times the card traced the network.
var traces := 0
## Pending while edits came in that the card has not traced yet.
var retrace: RLDebounce

var _context: RLEditorContext
var _watched: Array[Resource] = []


func _init(context: RLEditorContext, behavior_: RLBehavior, source_: RLNetworkPreviewSource) -> void:
	_context = context
	behavior = behavior_
	source = source_
	brief = RLNetworkBrief.new(context)
	brief.show_requested.connect(show_network)
	add_child(brief)
	retrace = RLDebounce.new(RETRACE_SECONDS, refresh)
	add_child(retrace)


## Traces the network again and shows it.
func refresh() -> void:
	traces += 1
	brief.show_document(source.preview(behavior, _context), NOT_TRACED)
	_watch()


func show_network() -> void:
	if brief.document != null:
		dialog = NetworkDialog.open(_context, brief.document)


func _request_trace() -> void:
	retrace.request()


func _watch() -> void:
	var next: Array[Resource] = [behavior]
	if behavior.network != null:
		next.append(behavior.network)
	for resource in _watched:
		if not next.has(resource):
			_forget(resource)
	for resource in next:
		if not resource.changed.is_connected(_request_trace):
			resource.changed.connect(_request_trace)
	_watched = next


func _forget(resource: Resource) -> void:
	if is_instance_valid(resource) and resource.changed.is_connected(_request_trace):
		resource.changed.disconnect(_request_trace)


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_ENTER_TREE:
			if traces == 0:
				refresh()
			else:
				_watch()
			if not _context.project_edited.is_connected(_request_trace):
				_context.project_edited.connect(_request_trace)
		NOTIFICATION_EXIT_TREE, NOTIFICATION_PREDELETE:
			if _context.project_edited.is_connected(_request_trace):
				_context.project_edited.disconnect(_request_trace)
			for resource in _watched:
				_forget(resource)
			_watched.clear()
