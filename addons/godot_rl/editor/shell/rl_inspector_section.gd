@tool
@abstract
class_name RLInspectorSection
extends RLEditorView
## Rows GodotRL adds to the Inspector for some objects (RLAcademy, RLBehavior, a config resource): handles() picks the
## objects; parse_begin(), parse_property() and parse_end() add controls through the sink as the Inspector lists the
## object. Godot's own rows stay unless parse_property() returns true.

const RLInspectorSink := preload("res://addons/godot_rl/editor/shell/inspector_sink.gd")

## What the section's host was built with: the hub, the run library and the editor. Set when the host creates the
## section, before the Inspector lists anything.
var context: RLEditorContext


func title() -> String:
	return ""


@abstract func handles(object: Object) -> bool


func parse_begin(_object: Object, _sink: RLInspectorSink) -> void:
	pass


## True when the section replaced the property's row (Godot's is then left out).
func parse_property(_object: Object, _property: StringName, _sink: RLInspectorSink) -> bool:
	return false


func parse_end(_object: Object, _sink: RLInspectorSink) -> void:
	pass
