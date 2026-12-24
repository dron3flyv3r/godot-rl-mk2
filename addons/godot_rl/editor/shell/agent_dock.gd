@tool
extends ScrollContainer
## The Agent dock: every RLAgentDockSection by order, each under a section header with its title, fed every message
## the running game sends. No section is listed here: they are found when the dock is made. Preloaded, no class_name.

const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

var context: RLEditorContext
var sections: Array[RLAgentDockSection] = []
var _column := VBoxContainer.new()
var _channel: Object


func _init(context_: RLEditorContext) -> void:
	context = context_
	name = &"Agent"
	horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(_column)
	for view in ViewCatalog.create(RLAgentDockSection, context):
		var section: RLAgentDockSection = view
		sections.append(section)
		if not section.title().is_empty():
			var header := RLSectionHeader.new(section.title())
			header.icon_name = section.icon_name()
			_column.add_child(header)
		_column.add_child(section.build(context))
	context.hub.message_received.connect(_on_message)
	context.hub.launch_changed.connect(_on_launch_changed)


func _on_message(message: RLDebugMessage) -> void:
	for section in sections:
		section.receive(message)


## Another game attached, or the game's channel closed: every section shows nothing until the next report.
func _on_launch_changed() -> void:
	var channel := context.hub.channel
	if channel == _channel and channel != null and channel.is_open():
		return
	_channel = channel
	for section in sections:
		section.clear()
