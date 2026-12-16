@tool
extends RefCounted
## The widgets that edit a lesson's value for one parameter, typed by the parameter: a switch for a bool, a drop-down of
## the declared names for an enum, a whole-number box for an int range, a number box limited to the range the parameter
## declares for a float, one such box per axis for a vector. The settings of a value kind that hold values of the
## parameter (RLParamValue.field_properties()) take these; its other settings are plain. Preloaded, no class_name.

const BOOL_ID := &"bool"
const ENUM_ID := &"enum"
const INT_ID := &"int"
const FALLBACK_STEP := 0.001
const AXES := 3


## True when the setting `info` of `value` applies to a parameter shaped like `field` (a vector setting to a vector
## parameter, a number setting to a scalar one); the value's other settings always apply.
static func applies(value: RLParamValue, field: RLField, info: Dictionary) -> bool:
	if not value.field_properties().has(info["name"]):
		return true
	var vector_setting: bool = info["type"] == TYPE_VECTOR3 or info["type"] == TYPE_PACKED_VECTOR3_ARRAY
	return vector_setting == (field.size > 1)


## The widget for a setting that holds values of `field`'s kind, or null for the usual one.
static func widget(value: RLParamValue, field: RLField, info: Dictionary, current: Variant, set_value: Callable) -> Control:
	if not value.field_properties().has(info["name"]):
		return null
	if info["type"] == TYPE_FLOAT:
		return _scalar(field, float(current), set_value)
	if info["type"] == TYPE_VECTOR3:
		return _vector(field, current, set_value)
	return null


## A value the parameter allows, to start a new entry from: the middle of its range, its first declared value, or zero.
static func starting_value(field: RLField) -> float:
	if field.space_discrete:
		return float(field.choice_values[0]) if not field.choice_values.is_empty() else 0.0
	if is_finite(field.low) and is_finite(field.high):
		return (field.low + field.high) * 0.5
	return clampf(0.0, field.low, field.high)


static func _scalar(field: RLField, current: float, set_value: Callable) -> Control:
	match field.kind.id:
		BOOL_ID:
			var check := CheckBox.new()
			check.set_pressed_no_signal(current != 0.0)
			check.toggled.connect(func(pressed: bool) -> void: set_value.call(1.0 if pressed else 0.0))
			return check
		ENUM_ID:
			return _names(field, current, set_value)
	var box := SpinBox.new()
	var whole: bool = field.kind.id == INT_ID
	box.step = 1.0 if whole else FALLBACK_STEP
	box.min_value = float(field.choice_values[0]) if whole and not field.choice_values.is_empty() else (field.low if is_finite(field.low) else -1e12)
	box.max_value = float(field.choice_values[-1]) if whole and not field.choice_values.is_empty() else (field.high if is_finite(field.high) else 1e12)
	box.set_value_no_signal(current)
	box.value_changed.connect(func(number: float) -> void: set_value.call(number))
	return box


static func _names(field: RLField, current: float, set_value: Callable) -> Control:
	var picker := OptionButton.new()
	for i in field.labels.size():
		var declared := field.choice_values[i] if i < field.choice_values.size() else i
		picker.add_item(field.labels[i].capitalize(), declared)
	picker.select(maxi(picker.get_item_index(int(current)), 0))
	picker.item_selected.connect(func(index: int) -> void: set_value.call(float(picker.get_item_id(index))))
	return picker


static func _vector(field: RLField, current: Variant, set_value: Callable) -> Control:
	var axes := HBoxContainer.new()
	var latest := [current]
	for axis in mini(field.size, AXES):
		var box := SpinBox.new()
		box.step = FALLBACK_STEP
		box.min_value = field.low if is_finite(field.low) else -1e12
		box.max_value = field.high if is_finite(field.high) else 1e12
		box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		box.set_value_no_signal(current[axis])
		box.value_changed.connect(func(number: float) -> void:
			var next: Vector3 = latest[0]
			next[axis] = number
			latest[0] = next
			set_value.call(next))
		axes.add_child(box)
	return axes
