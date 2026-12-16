@tool
extends VBoxContainer
## The parameters one lesson (or the base) sets: a row for each, with the parameter's name, how it is drawn (the kinds
## found in the project: constant, range, ramp, choice) and that kind's own settings typed by the parameter; a drop-down
## adds a parameter of the parameter script that the lesson does not set yet. Nothing is typed by hand: a name or a kind
## is picked, a number is bounded by the range its parameter declares. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const ResourceFields := preload("res://addons/godot_rl/editor/ui/resource_fields.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ParamValueWidgets := preload("res://addons/godot_rl/training/Curriculum/inspector/param_value_widgets.gd")

const ADD_PROMPT := "Add parameter…"
const KIND_PREFIX := "RLParam"
const REMOVE_TIP := "Remove this parameter from the lesson"

## (lesson: RLLesson, property: StringName, value) -> void: how a change is applied (undoable).
var apply := Callable()
## () -> RLLesson: the lesson to change, made when it does not exist yet (the base).
var lesson_provider := Callable()

var lesson: RLLesson
var schema: RLSchema
var _kind_scripts: Array[Script] = []


func _init() -> void:
	for script in GlobalClasses.extending(&"RLParamValue"):
		_kind_scripts.append(script)


func bind(lesson_: RLLesson, schema_: RLSchema) -> void:
	lesson = lesson_
	schema = schema_
	for child in get_children():
		remove_child(child)
		child.queue_free()
	if lesson != null:
		for param in lesson.values:
			add_child(_row_for(param, lesson.values[param]))
	if schema != null:
		add_child(_add_picker())


## The row of a parameter, or null.
func row_of(param: StringName) -> Control:
	for child in get_children():
		if child.has_meta(&"param") and child.get_meta(&"param") == param:
			return child
	return null


func kind_picker_of(param: StringName) -> OptionButton:
	var row := row_of(param)
	return row.get_node(^"Header/Kind") as OptionButton if row != null else null


func fields_of(param: StringName) -> Control:
	var row := row_of(param)
	return row.get_node_or_null(^"Fields") as Control if row != null else null


func add_picker() -> OptionButton:
	return get_child(get_child_count() - 1) as OptionButton


func remove_button_of(param: StringName) -> Button:
	var row := row_of(param)
	return row.get_node(^"Header/Remove") as Button if row != null else null


func _row_for(param: StringName, value: RLParamValue) -> Control:
	var row := VBoxContainer.new()
	row.set_meta(&"param", param)
	var field := schema.find(param) if schema != null else null
	var header := HBoxContainer.new()
	header.name = &"Header"
	row.add_child(header)
	var caption := Label.new()
	caption.text = field.label if field != null else "%s (not in the parameter script)" % param
	caption.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	header.add_child(caption)
	var kind := _kind_picker(param, value)
	kind.name = &"Kind"
	header.add_child(kind)
	var remove := Button.new()
	remove.name = &"Remove"
	remove.flat = true
	remove.icon = RLTheme.icon(self, &"Remove") if is_inside_tree() and RLTheme.has_icon(self, &"Remove") else null
	remove.text = "" if remove.icon != null else "✕"
	remove.tooltip_text = REMOVE_TIP
	remove.pressed.connect(func() -> void: _remove(param))
	header.add_child(remove)
	if value != null and field != null:
		row.add_child(_fields_for(param, value, field))
	return row


func _kind_picker(param: StringName, value: RLParamValue) -> OptionButton:
	var picker := OptionButton.new()
	for i in _kind_scripts.size():
		picker.add_item(String(_kind_scripts[i].get_global_name()).trim_prefix(KIND_PREFIX))
		if value != null and value.get_script() == _kind_scripts[i]:
			picker.select(i)
	picker.item_selected.connect(func(index: int) -> void: _change_kind(param, _kind_scripts[index]))
	return picker


func _fields_for(param: StringName, value: RLParamValue, field: RLField) -> Control:
	var fields := ResourceFields.new()
	fields.name = &"Fields"
	fields.apply = func(owner: Object, property: StringName, next: Variant) -> void: apply.call(owner, property, next)
	fields.accepts = func(info: Dictionary) -> bool: return ParamValueWidgets.applies(value, field, info)
	fields.custom_widget = func(info: Dictionary, current: Variant, set_value: Callable) -> Control:
		return ParamValueWidgets.widget(value, field, info, current, set_value)
	fields.bind(value)
	return fields


func _add_picker() -> OptionButton:
	var picker := OptionButton.new()
	picker.add_item(ADD_PROMPT)
	for field in schema.fields:
		if lesson == null or not lesson.values.has(field.name):
			picker.add_item(field.label)
			picker.set_item_metadata(picker.item_count - 1, field.name)
	picker.disabled = picker.item_count == 1
	picker.item_selected.connect(func(index: int) -> void:
		if index > 0:
			_add(picker.get_item_metadata(index)))
	return picker


func _add(param: StringName) -> void:
	var field := schema.find(param)
	var constant := RLParamConstant.of(ParamValueWidgets.starting_value(field))
	_set_values(_with(param, constant))


func _change_kind(param: StringName, kind: Script) -> void:
	var value: RLParamValue = kind.new()
	_start_in_range(value, schema.find(param))
	_set_values(_with(param, value))


func _remove(param: StringName) -> void:
	var next: Dictionary[StringName, RLParamValue] = {}
	for key in lesson.values:
		if key != param:
			next[key] = lesson.values[key]
	_set_values(next)


func _with(param: StringName, value: RLParamValue) -> Dictionary[StringName, RLParamValue]:
	var next: Dictionary[StringName, RLParamValue] = {}
	if lesson != null:
		for key in lesson.values:
			next[key] = lesson.values[key]
	next[param] = value
	return next


func _set_values(values: Dictionary[StringName, RLParamValue]) -> void:
	if lesson == null:
		lesson = lesson_provider.call()
	apply.call(lesson, &"values", values)
	bind(lesson, schema)


## A kind's own defaults may lie outside the parameter's range; its value settings start at one the parameter allows.
func _start_in_range(value: RLParamValue, field: RLField) -> void:
	if field == null:
		return
	for property in value.field_properties():
		if typeof(value.get(property)) == TYPE_FLOAT:
			value.set(property, ParamValueWidgets.starting_value(field))
	if field.size == 1 and value is RLParamRange:
		value.max = minf(field.high, value.min + 1.0) if is_finite(field.high) and field.kind.id != &"bool" else value.min + 1.0
	if field.size == 1 and value is RLParamRamp:
		value.to = minf(field.high, value.from + 1.0) if is_finite(field.high) and field.kind.id != &"bool" else value.from + 1.0
