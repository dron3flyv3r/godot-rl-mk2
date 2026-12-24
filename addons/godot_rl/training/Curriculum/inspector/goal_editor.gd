@tool
extends VBoxContainer
## A lesson's goal: what is measured, how it is compared, against what threshold, over how many episodes, and the least
## steps the lesson lasts. The threshold is limited to what the measure can be (a success rate is 0 to 1); the metric
## of a metric goal is picked from the metrics the scene's agents declare; a steps goal needs no window. A change of the
## goal from elsewhere (an undo) shows at once: another measure makes the rows again, any other value moves its widget.
## Preloaded, no class_name.

const RLResourceFields := preload("res://addons/godot_rl/editor/ui/resource_fields.gd")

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
var fields: RLResourceFields
var _shown_measure := -1


func bind(goal_: RLLessonGoal) -> void:
	if goal != null and goal.changed.is_connected(_on_goal_changed):
		goal.changed.disconnect(_on_goal_changed)
	goal = goal_
	for child in get_children():
		remove_child(child)
		child.queue_free()
	fields = null
	if goal == null:
		return
	goal.changed.connect(_on_goal_changed)
	_shown_measure = goal.measure
	fields = RLResourceFields.new()
	fields.apply = func(target: Object, property: StringName, value: Variant) -> void:
		apply.call(target, property, value)
		if property == MEASURE and goal.measure != _shown_measure:
			bind(goal)
	fields.accepts = _shows
	fields.custom_widget = _own_widget
	fields.bind(goal)
	add_child(fields)


func _on_goal_changed() -> void:
	if goal.measure != _shown_measure:
		bind(goal)
		return
	var threshold := fields.widget_of(THRESHOLD) as SpinBox
	if threshold != null:
		threshold.set_value_no_signal(goal.threshold)
	var metric := fields.widget_of(METRIC) as OptionButton
	if metric != null:
		var selected := 0
		for i in range(1, metric.item_count):
			if metric.get_item_text(i) == String(goal.metric):
				selected = i
		metric.select(selected)


func _shows(info: Dictionary) -> bool:
	match info["name"]:
		METRIC:
			return goal.measure == RLLessonGoal.RLMeasure.METRIC
		WINDOW:
			return goal.measure != RLLessonGoal.RLMeasure.STEPS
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
	var is_rate := goal.measure == RLLessonGoal.RLMeasure.SUCCESS_RATE
	box.min_value = 0.0 if is_rate else -1e12
	box.max_value = RATE_MAX if is_rate else 1e12
	box.set_value_no_signal(current)
	box.value_changed.connect(func(number: float) -> void: set_value.call(number))
	return box


func _metric_picker(current: String, set_value: Callable) -> Control:
	var picker := OptionButton.new()
	var names: PackedStringArray = metrics_provider.call() if metrics_provider.is_valid() else PackedStringArray()
	if not current.is_empty() and not names.has(current):
		names.append(current)
	picker.add_item(NO_METRIC)
	for metric_name in names:
		picker.add_item(metric_name)
		if metric_name == current:
			picker.select(picker.item_count - 1)
	picker.item_selected.connect(func(index: int) -> void: set_value.call(StringName(picker.get_item_text(index)) if index > 0 else StringName()))
	return picker
