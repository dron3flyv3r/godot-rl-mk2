@tool
extends VBoxContainer
## A lesson's goal: what is measured, how it is compared, against what threshold, over how many episodes, and the least
## steps the lesson lasts. The threshold is limited to what the measure can be (a success rate is 0 to 1); the metric
## of a metric goal is picked from the metrics the scene's agents declare; a steps goal needs no window. Preloaded, no
## class_name.

const ResourceFields := preload("res://addons/godot_rl/editor/ui/resource_fields.gd")

const RATE_MAX := 1.0
const NO_METRIC := "(pick a metric)"
const THRESHOLD := &"threshold"
const METRIC := &"metric"
const WINDOW := &"window"
const MEASURE := &"measure"

## (goal, property, value) -> void: how a change is applied (undoable).
var apply := Callable()
## () -> PackedStringArray: the metrics the scene's agents declare ("game/final_distance").
var metrics_provider := Callable()

var goal: RLLessonGoal
var fields: ResourceFields


func bind(goal_: RLLessonGoal) -> void:
	goal = goal_
	for child in get_children():
		remove_child(child)
		child.queue_free()
	fields = null
	if goal == null:
		return
	fields = ResourceFields.new()
	fields.apply = func(owner: Object, property: StringName, value: Variant) -> void:
		apply.call(owner, property, value)
		if property == MEASURE:
			bind(goal)
	fields.accepts = _shows
	fields.custom_widget = _own_widget
	fields.bind(goal)
	add_child(fields)


func _shows(info: Dictionary) -> bool:
	match info["name"]:
		METRIC:
			return goal.measure == RLLessonGoal.Measure.METRIC
		WINDOW:
			return goal.measure != RLLessonGoal.Measure.STEPS
	return true


func _own_widget(info: Dictionary, current: Variant, set_value: Callable) -> Control:
	if info["name"] == THRESHOLD:
		return _threshold_box(float(current), set_value)
	if info["name"] == METRIC:
		return _metric_picker(String(current), set_value)
	return null


func _threshold_box(current: float, set_value: Callable) -> Control:
	var box := SpinBox.new()
	box.step = 0.001
	var is_rate := goal.measure == RLLessonGoal.Measure.SUCCESS_RATE
	box.min_value = 0.0 if is_rate else -1e12
	box.max_value = RATE_MAX if is_rate else 1e12
	box.set_value_no_signal(current)
	box.value_changed.connect(func(number: float) -> void: set_value.call(number))
	return box


func _metric_picker(current: String, set_value: Callable) -> Control:
	var picker := OptionButton.new()
	var names := metrics_provider.call() if metrics_provider.is_valid() else PackedStringArray()
	if not current.is_empty() and not names.has(current):
		names.append(current)
	picker.add_item(NO_METRIC)
	for metric_name in names:
		picker.add_item(metric_name)
		if metric_name == current:
			picker.select(picker.item_count - 1)
	picker.item_selected.connect(func(index: int) -> void: set_value.call(StringName(picker.get_item_text(index)) if index > 0 else StringName()))
	return picker
