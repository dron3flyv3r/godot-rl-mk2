@tool
extends RefCounted
## Where an Inspector section puts what it adds while the Inspector lists an object: the editor's inspector plugin in
## the editor, a recording sink in tests. Preloaded, no class_name.

## Controls added before, between or after the properties, in order.
var controls: Array[Control] = []
## Property name -> the editor control that replaces its row.
var property_editors := {}


func add_control(control: Control) -> void:
	controls.append(control)


## Replaces the row of `property` with `editor` (an EditorProperty in the editor).
func add_property_editor(property: StringName, editor: Control) -> void:
	property_editors[property] = editor
