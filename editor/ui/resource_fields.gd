@tool
extends VBoxContainer
## The settings of a resource as typed widgets, one row each: a number as a spin box with the range its export gives, a
## switch as a check box, a choice as a drop-down, a vector as one box per axis, and a setting that holds another
## resource (a schedule in an optimizer, a distribution in a lesson) as a drop-down of every kind found plus that
## resource's own rows below. Rows are made once for a resource; a changed value moves only its widget. Every change goes
## through `apply` (object, property, value) so the owner decides how it is undone. When the resource announces a change
## (`changed`, as an undo does) every widget shows the value again and a setting that now holds another resource shows
## that one's rows. An export group's heading shows only above a row of it that is shown. A number with no step of its
## own is not rounded (a 1e-5 stays 1e-5). Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

## A setting changed through its widget.
signal changed(property: StringName)

const NONE_LABEL := "(none)"
## The arrows of a float with no step move it by a tenth of its size's power of ten; this for 0.
const ZERO_ARROW_STEP := 0.001
const SINGLE_DIGITS := 7
const NESTED_INDENT := 2

## (object, property, value): how a change is applied; empty: set directly.
var apply := Callable()
## (property info: Dictionary) -> bool: false leaves a setting out.
var accepts := Callable()
## (property info: Dictionary, value, set_value: Callable) -> Control: a widget of the owner's own for a setting, or null
## for the usual one. `set_value` takes the setting's new value.
var custom_widget := Callable()
var resource: Resource

## property -> widget (a Control, or the first of an HBox of axes)
var _widgets := {}
## property -> its property info, for the widgets ResourceFields made itself (not a custom widget)
var _infos := {}
var _nested := {}
var _headings := PackedStringArray()
var _grid: GridContainer


func _init() -> void:
	_grid = GridContainer.new()
	_grid.columns = 2
	_grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(_grid)


## Shows `resource_`'s settings (a new widget set; nothing for null).
func bind(resource_: Resource) -> void:
	if resource != null and resource.changed.is_connected(sync):
		resource.changed.disconnect(sync)
	resource = resource_
	_widgets.clear()
	_infos.clear()
	_nested.clear()
	_headings.clear()
	for child in _grid.get_children():
		_grid.remove_child(child)
		child.queue_free()
	if resource == null:
		return
	resource.changed.connect(sync)
	var heading := ""
	var prefix := ""
	for info in resource.get_property_list():
		if info["usage"] & PROPERTY_USAGE_GROUP:
			heading = String(info["name"])
			prefix = String(info["hint_string"])
		elif info["usage"] & PROPERTY_USAGE_CATEGORY or not String(info["name"]).begins_with(prefix):
			heading = ""
			prefix = ""
		if _is_shown(info) and _add_row(info, heading):
			heading = ""


## Shows the resource's values again (after an undo, or a change made elsewhere).
func sync() -> void:
	for property in _infos:
		_show_value(_infos[property], _widgets[property], resource.get(property))
	for property in _nested:
		_sync_nested(property)


## The group headings shown, in order.
func headings() -> PackedStringArray:
	return _headings


func properties() -> PackedStringArray:
	return PackedStringArray(_widgets.keys())


func widget_of(property: StringName) -> Control:
	return _widgets.get(property)


## The rows of the resource a setting holds (an optimizer's schedule), or null.
func nested_of(property: StringName) -> Control:
	return _nested.get(property)


func caption_of(property: StringName) -> Label:
	var widget: Control = _widgets.get(property)
	return _grid.get_child(widget.get_index() - 1) as Label if widget != null else null


func _is_shown(info: Dictionary) -> bool:
	if not info["usage"] & PROPERTY_USAGE_EDITOR or info["usage"] & PROPERTY_USAGE_CATEGORY or info["usage"] & PROPERTY_USAGE_GROUP:
		return false
	if info["name"] == &"script" or String(info["name"]).begins_with("resource_") or info["usage"] & PROPERTY_USAGE_READ_ONLY:
		return false
	return not accepts.is_valid() or accepts.call(info)


func _add_heading(text: String) -> void:
	_headings.append(text)
	var heading := Label.new()
	heading.text = text
	heading.add_theme_font_override(&"font", RLTheme.bold_font(self) if is_inside_tree() else ThemeDB.fallback_font)
	var filler := Control.new()
	_grid.add_child(heading)
	_grid.add_child(filler)


## Adds a setting's row, under `heading` when that is not empty; false when the setting has no widget.
func _add_row(info: Dictionary, heading: String) -> bool:
	var property: StringName = info["name"]
	var widget := _widget_for(info)
	if widget == null:
		return false
	if not heading.is_empty():
		_add_heading(heading)
	var caption := Label.new()
	caption.text = String(property).capitalize()
	caption.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	widget.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_grid.add_child(caption)
	_grid.add_child(widget)
	_widgets[property] = widget
	if info["type"] == TYPE_OBJECT:
		_add_nested(property)
	return true


func _widget_for(info: Dictionary) -> Control:
	var property: StringName = info["name"]
	var value: Variant = resource.get(property)
	if custom_widget.is_valid():
		var own: Control = custom_widget.call(info, value, func(next: Variant) -> void: _change(property, next))
		if own != null:
			return own
	var made := _made_widget(info, value)
	if made != null:
		_infos[property] = info
	return made


func _made_widget(info: Dictionary, value: Variant) -> Control:
	var property: StringName = info["name"]
	match info["type"]:
		TYPE_PACKED_FLOAT64_ARRAY, TYPE_PACKED_FLOAT32_ARRAY:
			return _list_widget(info, value)
		TYPE_BOOL:
			var check := CheckBox.new()
			check.set_pressed_no_signal(bool(value))
			check.toggled.connect(func(pressed: bool) -> void: _change(property, pressed))
			return check
		TYPE_INT, TYPE_FLOAT:
			return _number_widget(info, value)
		TYPE_VECTOR2, TYPE_VECTOR3:
			return _vector_widget(info, value)
		TYPE_STRING, TYPE_STRING_NAME:
			var edit := LineEdit.new()
			edit.text = String(value)
			edit.text_submitted.connect(func(text: String) -> void: _change(property, text if info["type"] == TYPE_STRING else StringName(text)))
			edit.focus_exited.connect(func() -> void: _change(property, edit.text if info["type"] == TYPE_STRING else StringName(edit.text)))
			return edit
		TYPE_OBJECT when info["hint"] == PROPERTY_HINT_RESOURCE_TYPE:
			return _kind_picker(info, value)
	return null


func _number_widget(info: Dictionary, value: Variant) -> Control:
	var property: StringName = info["name"]
	if info["hint"] == PROPERTY_HINT_ENUM:
		return _enum_picker(info, int(value))
	var box := SpinBox.new()
	var whole: bool = info["type"] == TYPE_INT
	var parts := String(info["hint_string"]).split(",") if info["hint"] == PROPERTY_HINT_RANGE else PackedStringArray()
	box.min_value = float(parts[0]) if parts.size() > 0 else -1e12
	box.max_value = float(parts[1]) if parts.size() > 1 else 1e12
	box.step = float(parts[2]) if parts.size() > 2 and parts[2].is_valid_float() else (1.0 if whole else 0.0)
	if box.step == 0.0:
		box.custom_arrow_step = arrow_step(float(value))
	box.allow_greater = parts.has("or_greater")
	box.allow_lesser = parts.has("or_less")
	box.exp_edit = parts.has("exp")
	box.set_value_no_signal(float(value) if whole else shown_number(float(value)))
	box.value_changed.connect(func(number: float) -> void: _change(property, int(round(number)) if whole else number))
	return box


func _list_widget(info: Dictionary, value: Variant) -> Control:
	var property: StringName = info["name"]
	var edit := LineEdit.new()
	edit.text = _list_text(value)
	var commit := func() -> void:
		var numbers: Variant = PackedFloat64Array() if info["type"] == TYPE_PACKED_FLOAT64_ARRAY else PackedFloat32Array()
		for part in edit.text.split(",", false):
			if part.strip_edges().is_valid_float():
				numbers.append(float(part))
		_change(property, numbers)
		edit.text = _list_text(numbers)
	edit.text_submitted.connect(func(_text: String) -> void: commit.call())
	edit.focus_exited.connect(commit)
	return edit


func _list_text(numbers: Variant) -> String:
	var parts := PackedStringArray()
	for number in numbers:
		parts.append(str(number).trim_suffix(".0"))
	return ", ".join(parts)


func _enum_picker(info: Dictionary, value: int) -> Control:
	var property: StringName = info["name"]
	var picker := OptionButton.new()
	var next := 0
	for entry in String(info["hint_string"]).split(","):
		var parts := entry.split(":")
		next = int(parts[1]) if parts.size() > 1 else next
		picker.add_item(parts[0].capitalize(), next)
		next += 1
	picker.select(picker.get_item_index(value))
	picker.item_selected.connect(func(index: int) -> void: _change(property, picker.get_item_id(index)))
	return picker


func _vector_widget(info: Dictionary, value: Variant) -> Control:
	var property: StringName = info["name"]
	var axes := HBoxContainer.new()
	var count := 2 if info["type"] == TYPE_VECTOR2 else 3
	for axis in count:
		var box := SpinBox.new()
		box.min_value = -1e12
		box.max_value = 1e12
		box.step = 0.0
		box.custom_arrow_step = arrow_step(value[axis])
		box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		box.set_value_no_signal(shown_number(value[axis]))
		box.value_changed.connect(func(number: float) -> void:
			var next: Variant = resource.get(property)
			next[axis] = number
			_change(property, next))
		axes.add_child(box)
	return axes


## How far one arrow click moves a float with no step: a tenth of its power of ten (0.0003 by 0.0001; 1e-5 by 1e-6).
## `value` to the digits a single-precision setting holds (a C# float's 1e-5 arrives as 0.0000099999997), so it reads
## as written.
static func shown_number(value: float) -> float:
	if value == 0.0 or not is_finite(value):
		return value
	var decimals := SINGLE_DIGITS - 1 - int(floorf(log(absf(value)) / log(10.0)))
	return String.num(value, maxi(decimals, 0)).to_float()


static func arrow_step(value: float) -> float:
	if value == 0.0 or not is_finite(value):
		return ZERO_ARROW_STEP
	return pow(10.0, floorf(log(absf(value)) / log(10.0)) - 1.0)


## Shows `value` in a widget ResourceFields made for `info`, without a change signal.
func _show_value(info: Dictionary, widget: Control, value: Variant) -> void:
	match info["type"]:
		TYPE_PACKED_FLOAT64_ARRAY, TYPE_PACKED_FLOAT32_ARRAY:
			_show_text(widget as LineEdit, _list_text(value))
		TYPE_BOOL:
			(widget as CheckBox).set_pressed_no_signal(bool(value))
		TYPE_INT, TYPE_FLOAT:
			if widget is OptionButton:
				widget.select(widget.get_item_index(int(value)))
			else:
				(widget as SpinBox).set_value_no_signal(float(value) if info["type"] == TYPE_INT else shown_number(float(value)))
		TYPE_VECTOR2, TYPE_VECTOR3:
			for axis in widget.get_child_count():
				(widget.get_child(axis) as SpinBox).set_value_no_signal(shown_number(value[axis]))
		TYPE_STRING, TYPE_STRING_NAME:
			_show_text(widget as LineEdit, String(value))
		TYPE_OBJECT:
			var picker := widget as OptionButton
			var selected := 0
			for i in range(1, picker.item_count):
				if value != null and value.get_script() == picker.get_item_metadata(i):
					selected = i
			picker.select(selected)


static func _show_text(edit: LineEdit, text: String) -> void:
	if edit.text != text:
		edit.text = text


func _kind_picker(info: Dictionary, value: Variant) -> Control:
	var property: StringName = info["name"]
	var picker := OptionButton.new()
	picker.add_item(NONE_LABEL)
	var scripts := GlobalClasses.extending(StringName(info["hint_string"]))
	var selected := 0
	for script in scripts:
		picker.add_item(String(script.get_global_name()))
		picker.set_item_metadata(picker.item_count - 1, script)
		if value != null and value.get_script() == script:
			selected = picker.item_count - 1
	picker.select(selected)
	picker.item_selected.connect(func(index: int) -> void:
		_change(property, picker.get_item_metadata(index).new() if index > 0 else null)
		_sync_nested(property))
	return picker


func _add_nested(property: StringName) -> void:
	var nested = get_script().new()
	nested.apply = apply
	nested.changed.connect(func(changed_property: StringName) -> void: changed.emit(changed_property))
	nested.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var value: Resource = resource.get(property)
	nested.bind(value)
	_nested[property] = nested
	var margin := MarginContainer.new()
	margin.add_theme_constant_override(&"margin_left", NESTED_INDENT * int(RLTheme.line_height(self) if is_inside_tree() else 8.0))
	margin.add_child(nested)
	margin.visible = value != null
	var spacer := Control.new()
	_grid.add_child(spacer)
	_grid.add_child(margin)
	nested.set_meta(&"holder", margin)


## The rows under a setting that holds a resource follow the resource it holds now.
func _sync_nested(property: StringName) -> void:
	var nested = _nested.get(property)
	if nested == null:
		return
	var value: Resource = resource.get(property)
	if nested.resource != value:
		nested.bind(value)
	nested.get_meta(&"holder").visible = value != null


func _change(property: StringName, value: Variant) -> void:
	if apply.is_valid():
		apply.call(resource, property, value)
	else:
		resource.set(property, value)
	changed.emit(property)
