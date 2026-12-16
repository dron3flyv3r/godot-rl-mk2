@tool
extends EditorInspectorPlugin
## The editor's side of the Inspector sections: forwards every object the Inspector lists to the inspector host, and
## what the sections add to the Inspector. Made only inside the editor. Preloaded, no class_name.

const InspectorHost := preload("res://addons/godot_rl/editor/shell/inspector_host.gd")
const InspectorSink := preload("res://addons/godot_rl/editor/shell/inspector_sink.gd")
const PropertyShell := preload("res://addons/godot_rl/editor/shell/property_shell.gd")


class PluginSink:
	extends "res://addons/godot_rl/editor/shell/inspector_sink.gd"

	var plugin: EditorInspectorPlugin

	func add_control(control: Control) -> void:
		plugin.add_custom_control(control)

	func add_property_editor(property: StringName, editor: Control) -> void:
		plugin.add_property_editor(property, editor if editor is EditorProperty else PropertyShell.new(property, editor))


var host: InspectorHost
var _sink := PluginSink.new()


func _init(host_: InspectorHost) -> void:
	host = host_
	_sink.plugin = self


func _can_handle(object: Object) -> bool:
	return host.can_handle(object)


func _parse_begin(object: Object) -> void:
	host.parse_begin(object, _sink)


func _parse_property(object: Object, _type: Variant.Type, name: String, _hint: PropertyHint, _hint_text: String,
		_usage: int, _wide: bool) -> bool:
	return host.parse_property(object, name, _sink)


func _parse_end(object: Object) -> void:
	host.parse_end(object, _sink)
