@tool
extends Control
## Base of the charts with a line of text and a track under it for every row: the label at the left, beside its colour when there are
## several rows, and the value at the right. A chart extends this and draws what is on the tracks. Preloaded, no class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ROW_LINES := 2.3
const TRACK_LINES := 0.65
const GAP_LINES := 0.5
const SWATCH_LINES := 0.65
const LEAST_WIDTH_LINES := 10.0
const AXIS_LINES := 1.3
## The most of the width the values take.
const VALUE_SHARE := 0.6

var _labels := PackedStringArray()
var _texts := PackedStringArray()


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS


func row_count() -> int:
	return _labels.size()


## How each row's value reads.
func texts() -> PackedStringArray:
	return _texts


## The field of a row that the values are drawn in.
func track_rect(row: int) -> Rect2:
	var line := RLTheme.line_height(self)
	return Rect2(0.0, line * (ROW_LINES * row + 1.1), size.x, line * TRACK_LINES)


## The colour of a row: that of the same place in the other charts of a page.
func row_color(row: int) -> Color:
	return RLTheme.run(self, row)


func _show_rows(labels: PackedStringArray, texts_: PackedStringArray) -> void:
	_labels = labels
	_texts = texts_
	update_minimum_size()
	queue_redraw()


## Draws what a row's track holds.
func _draw_track(_row: int, _track: Rect2) -> void:
	pass


## What stands under the first and the last end of the tracks; empty for no such line.
func _axis_ends() -> PackedStringArray:
	return PackedStringArray()


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), RLTheme.line_height(self, ROW_LINES * row_count() + (AXIS_LINES if not _axis_ends().is_empty() else 0.0)))


func _get_tooltip(at: Vector2) -> String:
	var row := floori(at.y / RLTheme.line_height(self, ROW_LINES))
	return "%s: %s" % [_labels[row], _texts[row]] if row >= 0 and row < row_count() else ""


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		update_minimum_size()
		queue_redraw()
	elif what == NOTIFICATION_RESIZED:
		queue_redraw()


func _draw() -> void:
	var line := RLTheme.line_height(self)
	var dim := RLTheme.dim_text(self)
	for row in row_count():
		var top := line * ROW_LINES * row
		var left := 0.0
		if row_count() > 1:
			draw_rect(Rect2(0.0, top + line * (1.0 - SWATCH_LINES) * 0.5, line * SWATCH_LINES, line * SWATCH_LINES), row_color(row))
			left = line * (SWATCH_LINES + GAP_LINES)
		var text := ChartText.fitted(self, _texts[row], size.x * VALUE_SHARE)
		var text_left := size.x - ChartText.width(self, text)
		ChartText.draw(self, Vector2(text_left, top), text, RLTheme.text(self))
		ChartText.draw(self, Vector2(left, top), ChartText.fitted(self, _labels[row], text_left - left - line * GAP_LINES), RLTheme.text(self))
		draw_rect(track_rect(row), RLTheme.field(self))
		_draw_track(row, track_rect(row))
	var ends := _axis_ends()
	if not ends.is_empty():
		var under := line * ROW_LINES * row_count()
		ChartText.draw(self, Vector2(0.0, under), ends[0], dim)
		ChartText.draw(self, Vector2(size.x - ChartText.width(self, ends[1]), under), ends[1], dim)
