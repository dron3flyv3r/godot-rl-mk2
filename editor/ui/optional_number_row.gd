@tool
extends "res://addons/godot_rl/editor/ui/object_row.gd"
## A setting that is switched on or off and holds a number when on, as one row: the switch, then the number, greyed while
## the switch is off. It edits two properties of an object (stop_at_reward_enabled and stop_at_reward). Every change goes
## through `apply` (object, property, value) so the owner decides how it is undone. Preloaded, no class_name.

const NumberField := preload("res://addons/godot_rl/editor/ui/number_field.gd")

## (object, property, value) -> void: how a change is applied; empty: set directly.
var apply := Callable()
var toggle := CheckBox.new()
var field := NumberField.new()

var _object: Object
var _switch_property: StringName
var _number_property: StringName


func _init() -> void:
	toggle.toggled.connect(func(on: bool) -> void: _change(_switch_property, on))
	field.value_changed.connect(func(number: float) -> void: _change(_number_property, number))
	field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(toggle)
	add_child(field)


## Edits `switch_property` (a bool) and `number_property` (a float) of `object`.
func bind(object: Object, switch_property: StringName, number_property: StringName) -> void:
	_object = object
	_switch_property = switch_property
	_number_property = number_property
	refresh()


func refresh() -> void:
	toggle.set_pressed_no_signal(bool(_object.get(_switch_property)))
	field.set_value_no_signal(float(_object.get(_number_property)))
	field.editable = toggle.button_pressed


func _change(property: StringName, value: Variant) -> void:
	if apply.is_valid():
		apply.call(_object, property, value)
	else:
		_object.set(property, value)
	refresh()
