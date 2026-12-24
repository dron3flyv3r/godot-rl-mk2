@tool
extends EditorInspectorPlugin
## The editor's side of the Inspector sections: forwards every object the Inspector lists to the inspector host, and
## what the sections add to the Inspector: rows replaced, controls between the properties and controls under a row. Made only inside the editor. Preloaded, no class_name.

const RLInspectorHost := preload("res://addons/godot_rl/editor/shell/inspector_host.gd")
const RLInspectorSink := preload("res://addons/godot_rl/editor/shell/inspector_sink.gd")
const PropertyShell := preload("res://addons/godot_rl/editor/shell/property_shell.gd")


class RLPluginSink:
	extends "res://addons/godot_rl/editor/shell/inspector_sink.gd"

	var plugin: EditorInspectorPlugin

	func add_control(control: Control) -> void:
		plugin.add_custom_control(control)

	func add_property_editor(property: StringName, editor: Control) -> void:
		plugin.add_property_editor(property, editor if editor is EditorProperty else PropertyShell.new(property, editor))


var host: RLInspectorHost
var _sink := RLPluginSink.new()
## Set while Godot's own row of a property is made here: making it asks the inspector plugins again.
var _making_row := false


func _init(host_: RLInspectorHost) -> void:
	host = host_
	_sink.plugin = self


func _can_handle(object: Object) -> bool:
	return host.can_handle(object)


func _parse_begin(object: Object) -> void:
	host.parse_begin(object, _sink)


## A section may replace the row, or put controls under it: then the row (Godot's own unless a section replaced it) is
## added here, so they follow it.
func _parse_property(object: Object, type: Variant.Type, name: String, hint: PropertyHint, hint_text: String,
		usage: int, wide: bool) -> bool:
	if _making_row:
		return false
	var replaced := host.parse_property(object, name, _sink)
	var below := _sink.take_controls_below(name)
	if below.is_empty():
		return replaced
	if not replaced:
		_making_row = true
		var row := EditorInspector.instantiate_property_editor(object, type, name, hint, hint_text, usage, wide)
		_making_row = false
		add_property_editor(name, row)
	for control: Control in below:
		add_custom_control(control)
	return true


func _parse_end(object: Object) -> void:
	host.parse_end(object, _sink)
