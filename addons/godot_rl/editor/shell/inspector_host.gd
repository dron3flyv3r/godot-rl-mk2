@tool
extends RefCounted
## Hands an object the Inspector lists to every RLInspectorSection that handles it, by order. The editor's inspector
## plugin (inspector_plugin.gd) forwards to this; tests call it with a recording sink. No section is listed here.
## Preloaded, no class_name.

const RLInspectorSink := preload("res://addons/godot_rl/editor/shell/inspector_sink.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")

var sections: Array[RLInspectorSection] = []


func _init(context: RLEditorContext) -> void:
	for view in ViewCatalog.create(RLInspectorSection, context):
		var section: RLInspectorSection = view
		section.context = context
		sections.append(section)


func can_handle(object: Object) -> bool:
	return sections.any(func(section: RLInspectorSection) -> bool: return section.handles(object))


func parse_begin(object: Object, sink: RLInspectorSink) -> void:
	for section in sections:
		if section.handles(object):
			section.parse_begin(object, sink)


## True when a section replaced the property's row.
func parse_property(object: Object, property: StringName, sink: RLInspectorSink) -> bool:
	for section in sections:
		if section.handles(object) and section.parse_property(object, property, sink):
			return true
	return false


func parse_end(object: Object, sink: RLInspectorSink) -> void:
	for section in sections:
		if section.handles(object):
			section.parse_end(object, sink)
