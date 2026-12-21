@tool
extends RefCounted
## Where an Inspector section puts what it adds while the Inspector lists an object: the editor's inspector plugin in
## the editor, a recording sink in tests. Preloaded, no class_name.

## Controls added before, between or after the properties, in order.
var controls: Array[Control] = []
## Property name -> the editor control that replaces its row.
var property_editors := {}
## Property name -> the controls right under its row, in order.
var controls_below := {}


func add_control(control: Control) -> void:
	controls.append(control)


## Replaces the row of `property` with `editor` (an EditorProperty in the editor).
func add_property_editor(property: StringName, editor: Control) -> void:
	property_editors[property] = editor


## Puts `control` right under the row of `property` (Godot's row stays as it is).
func add_control_below(property: StringName, control: Control) -> void:
	if not controls_below.has(property):
		controls_below[property] = []
	controls_below[property].append(control)


## The controls put under `property` since the last call, which the sink forgets.
func take_controls_below(property: StringName) -> Array:
	var taken: Array = controls_below.get(property, [])
	controls_below.erase(property)
	return taken
