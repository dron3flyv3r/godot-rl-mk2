@tool
class_name RLNumberOptionField
extends RLToolOptionField
## A number: a field, and a slider before it when the option has both limits.

const RLNumberField := preload("res://addons/godot_rl/editor/ui/number_field.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const SLIDER_WIDTH_EM := 8.0
const FIELD_WIDTH_EM := 6.0
## The steps of a slider over fractions.
const SLIDER_STEPS := 200.0

var field: RLNumberField
## Null without both limits.
var slider: HSlider

var _is_whole := false
var _is_dragging := false


func control_name() -> StringName:
	return &"number"


func build(option: RLToolOption) -> Control:
	_is_whole = option.is_whole
	var row := HBoxContainer.new()
	if option.min_value != null and option.max_value != null:
		slider = _slider(option)
		row.add_child(slider)
	field = RLNumberField.new()
	field.min_value = option.min_value if option.min_value != null else -INF
	field.max_value = option.max_value if option.max_value != null else INF
	field.allows_empty = option.is_optional
	field.tooltip_text = option.help
	field.value_changed.connect(_on_typed)
	field.emptied.connect(func() -> void: edited.emit(null, RLEditQueue.RLPace.NOW))
	row.add_child(field)
	row.theme_changed.connect(_fit.bind(row))
	return row


func show(option: RLToolOption) -> void:
	if option.value == null:
		field.show_empty()
		return
	field.set_value_no_signal(option.value)
	field.arrow_step = maxf(1.0, RLNumberField.step_for(field.value)) if _is_whole else RLNumberField.step_for(field.value)
	if slider != null:
		slider.set_value_no_signal(field.value)


func is_editing() -> bool:
	return _is_dragging or field.is_being_typed()


func set_enabled(enabled: bool) -> void:
	field.editable = enabled
	if slider != null:
		slider.editable = enabled


func _slider(option: RLToolOption) -> HSlider:
	var made := HSlider.new()
	made.min_value = option.min_value
	made.max_value = option.max_value
	made.step = 1.0 if _is_whole else (made.max_value - made.min_value) / SLIDER_STEPS
	made.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	made.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	made.tooltip_text = option.help
	made.drag_started.connect(func() -> void: _is_dragging = true)
	made.drag_ended.connect(_on_dragged)
	made.value_changed.connect(_on_slid)
	return made


func _on_typed(number: float) -> void:
	var taken := roundf(number) if _is_whole else number
	field.set_value_no_signal(taken)
	if slider != null:
		slider.set_value_no_signal(taken)
	edited.emit(_as_value(taken), RLEditQueue.RLPace.NOW)


func _on_slid(number: float) -> void:
	field.set_value_no_signal(number)
	edited.emit(_as_value(field.value), RLEditQueue.RLPace.STEADY)


func _on_dragged(is_changed: bool) -> void:
	_is_dragging = false
	if is_changed:
		edited.emit(_as_value(field.value), RLEditQueue.RLPace.NOW)


func _as_value(number: float) -> Variant:
	if _is_whole:
		return roundi(number)
	return number


func _fit(row: Control) -> void:
	field.custom_minimum_size.x = RLTheme.font_size(row) * FIELD_WIDTH_EM
	if slider != null:
		slider.custom_minimum_size.x = RLTheme.font_size(row) * SLIDER_WIDTH_EM
