@tool
extends Control
## A bar for each labelled value, one under the other: the label, the bar from zero (to the left for a negative value) and
## the value as text. A value that is no finite number has no bar, only its text. A label may have a second text (notes), and with
## is_signed zero is in the middle with a colour for each side. Preloaded, no class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ROW_LINES := 1.4
const BAR_LINES := 0.8
const GAP_LINES := 0.5
const LEAST_WIDTH_LINES := 10.0
## The most of the width the labels take.
const LABEL_SHARE := 0.4
const BAR_ALPHA := 0.75
## The most of the width the notes take; they are left to the tooltip when less than LEAST_BAR_SHARE would stay for the bars.
const NOTE_SHARE := 0.25
const LEAST_BAR_SHARE := 0.3
const TITLE_LINES := 1.4

## Set these before show_bars().
var is_signed := false
var notes := PackedStringArray()
var label_title := ""
var note_title := ""
## What each side means, for is_signed.
var low_title := ""
var high_title := ""

var _labels := PackedStringArray()
var _values := PackedFloat32Array()
var _texts := PackedStringArray()
var _label_width := 0.0
var _text_width := 0.0
var _note_width := 0.0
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
	return Rect2(room.x + (room.y - room.x) * from, _top() + line * (ROW_LINES * index + (ROW_LINES - BAR_LINES) * 0.5),
			(room.y - room.x) * (to - from), line * BAR_LINES)


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), _top() + RLTheme.line_height(self, ROW_LINES * bar_count()))


func _get_tooltip(at: Vector2) -> String:
	var index := _index_at(at)
	if index < 0:
		return ""
	return ": ".join([_labels[index], _texts[index]] if _note(index).is_empty() else [_labels[index], _note(index), _texts[index]])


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
	var index := floori((at.y - _top()) / RLTheme.line_height(self, ROW_LINES))
	return index if index >= 0 and index < bar_count() else -1


func _measure() -> void:
	_label_width = maxf(ChartText.widest(self, _labels), ChartText.width(self, label_title))
	_note_width = maxf(ChartText.widest(self, notes), ChartText.width(self, note_title))
	_text_width = ChartText.widest(self, _texts)
	_hovered = -1
	update_minimum_size()
	queue_redraw()


## Where the bars start and end, between the labels and the values.
func _bar_room() -> Vector2:
	var gap := RLTheme.line_height(self, GAP_LINES)
	var left := _label_room() + gap + (_note_room() + gap if _note_room() > 0.0 else 0.0)
	return Vector2(left, maxf(size.x - _text_width - gap, left))


func _label_room() -> float:
	return minf(_label_width, size.x * LABEL_SHARE)


func _note_room() -> float:
	var room := minf(_note_width, size.x * NOTE_SHARE)
	var others := _label_room() + _text_width + RLTheme.line_height(self, 3.0 * GAP_LINES)
	return room if size.x - others - room >= size.x * LEAST_BAR_SHARE else 0.0


func _note(index: int) -> String:
	return notes[index] if index < notes.size() else ""


## Where the first bar's row starts: under the titles, when there are any.
func _top() -> float:
	return RLTheme.line_height(self, TITLE_LINES) if bar_count() > 0 and not (label_title + note_title + low_title + high_title).is_empty() else 0.0


func _range() -> Vector2:
	var low := 0.0
	var high := 0.0
	for value in _values:
		if is_finite(value):
			low = minf(low, value)
			high = maxf(high, value)
	if is_signed:
		var far := maxf(-low, high)
		return Vector2(-far, far) if far > 0.0 else Vector2(-1.0, 1.0)
	return Vector2(low, high) if high > low else Vector2(0.0, 1.0)


func _draw() -> void:
	if bar_count() == 0:
		return
	var line := RLTheme.line_height(self)
	var room := _bar_room()
	var top := _top()
	var label_room := _label_room()
	var note_left := label_room + line * GAP_LINES
	var zero := room.x + (room.y - room.x) * -_ends.x / (_ends.y - _ends.x)
	_draw_titles(label_room, note_left, zero, room)
	for i in bar_count():
		var text_top := top + line * (ROW_LINES * i + (ROW_LINES - 1.0) * 0.5)
		var label := ChartText.fitted(self, _labels[i], label_room)
		ChartText.draw(self, Vector2(label_room - ChartText.width(self, label), text_top), label, RLTheme.text(self))
		if not _note(i).is_empty() and _note_room() > 0.0:
			ChartText.draw(self, Vector2(note_left, text_top), ChartText.fitted(self, _note(i), _note_room()), RLTheme.dim_text(self))
		if is_signed:
			draw_rect(Rect2(room.x, bar_rect(i).position.y, room.y - room.x, line * BAR_LINES), RLTheme.field(self))
		var color := RLTheme.opposite(self) if is_signed and _values[i] < 0.0 else RLTheme.run(self, 0)
		draw_rect(bar_rect(i), color if i == _hovered else Color(color, BAR_ALPHA))
		ChartText.draw(self, Vector2(size.x - ChartText.width(self, _texts[i]), text_top), _texts[i], RLTheme.text(self))
	draw_line(Vector2(zero, top), Vector2(zero, top + line * ROW_LINES * bar_count()), RLTheme.dim_text(self) if is_signed else RLTheme.grid(self))


## The titles of the labels, the notes and the two sides of zero.
func _draw_titles(label_room: float, note_left: float, zero: float, room: Vector2) -> void:
	var dim := RLTheme.dim_text(self)
	var gap := RLTheme.line_height(self, GAP_LINES)
	var label := ChartText.fitted(self, label_title, label_room)
	ChartText.draw(self, Vector2(label_room - ChartText.width(self, label), 0.0), label, dim)
	ChartText.draw(self, Vector2(note_left, 0.0), ChartText.fitted(self, note_title, _note_room()), dim)
	var low := ChartText.fitted(self, low_title, zero - room.x - gap)
	ChartText.draw(self, Vector2(zero - gap - ChartText.width(self, low), 0.0), low, dim)
	ChartText.draw(self, Vector2(zero + gap, 0.0), ChartText.fitted(self, high_title, room.y - zero - gap), dim)
