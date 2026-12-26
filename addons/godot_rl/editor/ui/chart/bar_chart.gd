@tool
extends Control
## A bar for each labelled value, one under the other: the label, the bar from zero (to the left for a negative value) and
## the value as text. A value that is no finite number has no bar, only its text. Preloaded, no class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ROW_LINES := 1.4
const BAR_LINES := 0.8
const GAP_LINES := 0.5
const LEAST_WIDTH_LINES := 10.0
## The most of the width the labels take.
const LABEL_SHARE := 0.4
const BAR_ALPHA := 0.75

var _labels := PackedStringArray()
var _values := PackedFloat32Array()
var _texts := PackedStringArray()
var _label_width := 0.0
var _text_width := 0.0
## The lowest and the highest value and zero.
var _ends := Vector2(0.0, 1.0)
var _hovered := -1


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS


## `texts`: how each value reads.
func show_bars(labels: PackedStringArray, values: PackedFloat32Array, texts: PackedStringArray) -> void:
	_labels = labels
	_values = values
	_texts = texts
	_ends = _range()
	_measure()


func bar_count() -> int:
	return _values.size()


## The bar at `index`; no width for a value that is not finite.
func bar_rect(index: int) -> Rect2:
	var line := RLTheme.line_height(self)
	var room := _bar_room()
	var span := _ends.y - _ends.x
	var value := _values[index] if is_finite(_values[index]) else 0.0
	var from := (minf(value, 0.0) - _ends.x) / span
	var to := (maxf(value, 0.0) - _ends.x) / span
	return Rect2(room.x + (room.y - room.x) * from, line * (ROW_LINES * index + (ROW_LINES - BAR_LINES) * 0.5),
			(room.y - room.x) * (to - from), line * BAR_LINES)


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self, ROW_LINES * bar_count()))


func _get_tooltip(at: Vector2) -> String:
	var index := _index_at(at)
	return "%s: %s" % [_labels[index], _texts[index]] if index >= 0 else ""


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_measure()
	elif what == NOTIFICATION_RESIZED:
		queue_redraw()
	elif what == NOTIFICATION_MOUSE_EXIT:
		_hover(-1)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		_hover(_index_at(event.position))


func _hover(index: int) -> void:
	if index != _hovered:
		_hovered = index
		queue_redraw()


func _index_at(at: Vector2) -> int:
	var index := floori(at.y / RLTheme.line_height(self, ROW_LINES))
	return index if index >= 0 and index < bar_count() else -1


func _measure() -> void:
	_label_width = ChartText.widest(self, _labels)
	_text_width = ChartText.widest(self, _texts)
	_hovered = -1
	update_minimum_size()
	queue_redraw()


## Where the bars start and end, between the labels and the values.
func _bar_room() -> Vector2:
	var gap := RLTheme.line_height(self, GAP_LINES)
	var left := minf(_label_width, size.x * LABEL_SHARE) + gap
	return Vector2(left, maxf(size.x - _text_width - gap, left))


func _range() -> Vector2:
	var low := 0.0
	var high := 0.0
	for value in _values:
		if is_finite(value):
			low = minf(low, value)
			high = maxf(high, value)
	return Vector2(low, high) if high > low else Vector2(0.0, 1.0)


func _draw() -> void:
	var line := RLTheme.line_height(self)
	var room := _bar_room()
	var color := RLTheme.run(self, 0)
	var label_room := room.x - line * GAP_LINES
	for i in bar_count():
		var top := line * (ROW_LINES * i + (ROW_LINES - 1.0) * 0.5)
		var label := ChartText.fitted(self, _labels[i], label_room)
		ChartText.draw(self, Vector2(label_room - ChartText.width(self, label), top), label, RLTheme.text(self))
		draw_rect(bar_rect(i), color if i == _hovered else Color(color, BAR_ALPHA))
		ChartText.draw(self, Vector2(size.x - ChartText.width(self, _texts[i]), top), _texts[i], RLTheme.text(self))
	if bar_count() > 0:
		var zero := room.x + (room.y - room.x) * -_ends.x / (_ends.y - _ends.x)
		draw_line(Vector2(zero, 0.0), Vector2(zero, line * ROW_LINES * bar_count()), RLTheme.grid(self))
