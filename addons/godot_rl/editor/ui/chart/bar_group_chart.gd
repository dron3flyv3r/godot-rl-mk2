@tool
extends Control
## For each label a bar of every series, one under the other, from zero (to the left for a negative value), with all values as text at
## the right. A value that is no finite number has no bar. Preloaded, no class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const BAR_LINES := 0.45
const LEAST_GROUP_LINES := 1.0
const GROUP_GAP_LINES := 0.35
const GAP_LINES := 0.5
const LEAST_WIDTH_LINES := 10.0
## The most of the width the labels take, and the values.
const LABEL_SHARE := 0.35
const TEXT_SHARE := 0.35

var _labels := PackedStringArray()
## The values of each series.
var _series: Array[PackedFloat32Array] = []
## How the values at each label read.
var _texts := PackedStringArray()
var _ends := Vector2(0.0, 1.0)


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS


func show_groups(labels: PackedStringArray, series: Array[PackedFloat32Array], texts: PackedStringArray) -> void:
	_labels = labels
	_series = series
	_texts = texts
	_ends = _range()
	update_minimum_size()
	queue_redraw()


func label_count() -> int:
	return _labels.size()


## The bar of a series at a label; no width for a value that is not finite.
func bar_rect(label: int, series: int) -> Rect2:
	var room := _bar_room()
	var value := _value(label, series)
	var known := value if is_finite(value) else 0.0
	var bar := RLTheme.line_height(self, BAR_LINES)
	var top := _group_top(label) + (_group_height() - bar * _series.size()) * 0.5 + bar * series
	var from := _to_x(minf(known, 0.0), room)
	return Rect2(from, top, _to_x(maxf(known, 0.0), room) - from, maxf(bar - 1.0, 1.0))


func _get_minimum_size() -> Vector2:
	var line := RLTheme.line_height(self)
	return Vector2(line * LEAST_WIDTH_LINES, label_count() * (_group_height() + line * GROUP_GAP_LINES))


func _get_tooltip(at: Vector2) -> String:
	var label := floori(at.y / (_group_height() + RLTheme.line_height(self, GROUP_GAP_LINES)))
	return "%s: %s" % [_labels[label], _texts[label]] if label >= 0 and label < label_count() else ""


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		update_minimum_size()
		queue_redraw()
	elif what == NOTIFICATION_RESIZED:
		queue_redraw()


func _value(label: int, series: int) -> float:
	return _series[series][label] if label < _series[series].size() else NAN


func _group_height() -> float:
	return RLTheme.line_height(self, maxf(BAR_LINES * _series.size(), LEAST_GROUP_LINES))


func _group_top(label: int) -> float:
	return label * (_group_height() + RLTheme.line_height(self, GROUP_GAP_LINES))


func _to_x(value: float, room: Vector2) -> float:
	return lerpf(room.x, room.y, (value - _ends.x) / (_ends.y - _ends.x))


func _label_room() -> float:
	return minf(ChartText.widest(self, _labels), size.x * LABEL_SHARE)


func _text_room() -> float:
	return minf(ChartText.widest(self, _texts), size.x * TEXT_SHARE)


## Where the bars start and end, between the labels and the values.
func _bar_room() -> Vector2:
	var gap := RLTheme.line_height(self, GAP_LINES)
	var left := _label_room() + gap
	return Vector2(left, maxf(size.x - _text_room() - gap, left))


func _range() -> Vector2:
	var low := 0.0
	var high := 0.0
	for values in _series:
		for value in values:
			if is_finite(value):
				low = minf(low, value)
				high = maxf(high, value)
	return Vector2(low, high) if high > low else Vector2(0.0, 1.0)


func _draw() -> void:
	var line := RLTheme.line_height(self)
	var room := _bar_room()
	for label in label_count():
		var top := _group_top(label)
		var middle := top + (_group_height() - line) * 0.5
		ChartText.draw(self, Vector2(0.0, middle), ChartText.fitted(self, _labels[label], _label_room()), RLTheme.text(self))
		draw_rect(Rect2(room.x, top, room.y - room.x, _group_height()), RLTheme.field(self))
		for series in _series.size():
			draw_rect(bar_rect(label, series), RLTheme.run(self, series))
		var text := ChartText.fitted(self, _texts[label], _text_room())
		ChartText.draw(self, Vector2(size.x - ChartText.width(self, text), middle), text, RLTheme.text(self))
