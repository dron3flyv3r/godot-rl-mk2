@tool
extends Control
## Arrows from the middle of a disc, and beside it (under it on a narrow page) the label and the numbers of each in its colour. An
## arrow with a number that is not finite is not drawn, only listed. Preloaded, no class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## In text lines.
const DISC_LINES := 5.6
const GAP_LINES := 0.8
const ROW_LINES := 1.3
const SWATCH := Vector2(0.6, 0.2)
const STROKE_LINES := 0.18
const HEAD_LINES := 0.3
const LEAST_WIDTH_LINES := 8.0
## The longest arrow ends this far from the middle, as a share of the way to the rim.
const REACH_SHARE := 0.88
## The arrows stand beside the list when at least this much is left for it.
const LIST_LINES := 7.0

var _labels := PackedStringArray()
## With y pointing down.
var _ends := PackedVector2Array()
var _texts := PackedStringArray()
var _colors := PackedColorArray()
var _reach := 1.0


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS


## `texts`: how the numbers of each arrow read. `reach`: the length that reaches the rim; 0 for the longest arrow's.
func show_arrows(labels: PackedStringArray, ends: PackedVector2Array, texts: PackedStringArray, colors: PackedColorArray, reach := 0.0) -> void:
	_labels = labels
	_ends = ends
	_texts = texts
	_colors = colors
	_reach = reach if reach > 0.0 and is_finite(reach) else 0.0
	if _reach == 0.0:
		for end in ends:
			_reach = maxf(_reach, _length(end))
	update_minimum_size()
	queue_redraw()


func disc_center() -> Vector2:
	return Vector2.ONE * _radius()


## Where the arrow at `index` ends; the middle for one that is not drawn.
func arrow_end(index: int) -> Vector2:
	var length := _length(_ends[index])
	if length == 0.0 or _reach == 0.0:
		return disc_center()
	return disc_center() + Vector2(_ends[index].x / length, _ends[index].y / length) * minf(length / _reach, 1.0) * REACH_SHARE * _radius()


## A length that does not overflow; 0 for an end that is not finite.
static func _length(end: Vector2) -> float:
	return sqrt(float(end.x) * end.x + float(end.y) * end.y) if end.is_finite() else 0.0


func _get_minimum_size() -> Vector2:
	if _labels.is_empty():
		return Vector2.ZERO
	var line := RLTheme.line_height(self)
	var list := line * ROW_LINES * _labels.size()
	var disc := line * DISC_LINES
	return Vector2(line * LEAST_WIDTH_LINES, maxf(disc, list) if _is_beside() else disc + line * GAP_LINES + list)


func _get_tooltip(at: Vector2) -> String:
	for i in _labels.size():
		if _row_rect(i).has_point(at):
			return "%s: %s" % [_labels[i], _texts[i]]
	return ""


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_RESIZED:
		update_minimum_size()
		queue_redraw()


func _radius() -> float:
	return RLTheme.line_height(self, DISC_LINES) * 0.5


func _is_beside() -> bool:
	return size.x >= RLTheme.line_height(self, DISC_LINES + GAP_LINES + LIST_LINES)


func _row_rect(index: int) -> Rect2:
	var line := RLTheme.line_height(self)
	var disc := line * DISC_LINES
	var list := line * ROW_LINES * _labels.size()
	var from := Vector2(disc + line * GAP_LINES, maxf((disc - list) * 0.5, 0.0)) if _is_beside() else Vector2(0.0, disc + line * GAP_LINES)
	return Rect2(from.x, from.y + line * ROW_LINES * index, size.x - from.x, line * ROW_LINES)


func _draw() -> void:
	if _labels.is_empty():
		return
	var line := RLTheme.line_height(self)
	var middle := disc_center()
	var radius := _radius()
	draw_circle(middle, radius, RLTheme.field(self), true, -1.0, true)
	draw_line(middle - Vector2(radius, 0.0), middle + Vector2(radius, 0.0), RLTheme.grid(self))
	draw_line(middle - Vector2(0.0, radius), middle + Vector2(0.0, radius), RLTheme.grid(self))
	for i in range(_labels.size() - 1, -1, -1):
		if _ends[i].is_finite():
			draw_line(middle, arrow_end(i), _colors[i], line * STROKE_LINES, true)
			draw_circle(arrow_end(i), line * HEAD_LINES, _colors[i], true, -1.0, true)
	for i in _labels.size():
		_draw_row(i, line)


func _draw_row(index: int, line: float) -> void:
	var row := _row_rect(index)
	var swatch := SWATCH * line
	draw_rect(Rect2(row.position + Vector2(0.0, (row.size.y - swatch.y) * 0.5), swatch), _colors[index])
	var at := row.position + Vector2(swatch.x + line * 0.4, (row.size.y - line) * 0.5)
	var numbers := ChartText.width(self, _texts[index])
	var label := ChartText.fitted(self, _labels[index], row.end.x - at.x - numbers - line * 0.6)
	ChartText.draw(self, at, label, RLTheme.text(self))
	ChartText.draw(self, at + Vector2(ChartText.width(self, label) + line * 0.6, 0.0), _texts[index], RLTheme.dim_text(self))
