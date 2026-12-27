@tool
extends "res://addons/godot_rl/editor/ui/pick_area.gd"
## A line of buttons of which one is chosen, each with a label and a note in a colour of its own ("88 failure"). Preloaded, no
## class_name.

const ChartText := preload("res://addons/godot_rl/editor/ui/chart/chart_text.gd")

const GAP_LINES := 0.4
## A longer label is cut short; the tooltip has all of it.
const WIDEST_LABEL_LINES := 14.0

var _labels := PackedStringArray()
var _notes := PackedStringArray()
var _note_colors := PackedColorArray()


func show_choices(labels: PackedStringArray, notes: PackedStringArray, note_colors: PackedColorArray) -> void:
	_note_colors = note_colors
	if labels != _labels or notes != _notes:
		_labels = labels
		_notes = notes
		_items_changed()
	queue_redraw()


func item_text(index: int) -> String:
	return " ".join([_labels[index], _notes[index]].filter(func(text: String) -> bool: return not text.is_empty()))


func _lay_out(_width: float) -> Vector2:
	_rects.clear()
	var box := get_theme_stylebox(&"normal", &"Button")
	var line := RLTheme.line_height(self)
	var height := line + box.get_minimum_size().y
	var x := 0.0
	for i in _labels.size():
		var width := box.get_minimum_size().x + minf(ChartText.width(self, _labels[i]), line * WIDEST_LABEL_LINES)
		if not _notes[i].is_empty():
			width += line * GAP_LINES + minf(ChartText.width(self, _notes[i]), line * WIDEST_LABEL_LINES)
		_rects.append(Rect2(x, 0.0, ceilf(width), height))
		x = _rects[i].end.x + ceilf(line * GAP_LINES)
	_a_line = _labels.size()
	return Vector2(_rects.back().end.x, height) if not _rects.is_empty() else Vector2.ZERO


func _draw_item(index: int, rect: Rect2) -> void:
	var line := RLTheme.line_height(self)
	var state := &"pressed" if index == chosen else (&"hover" if is_hovered(index) else &"normal")
	var ink := &"font_pressed_color" if index == chosen else (&"font_hover_color" if is_hovered(index) else &"font_color")
	var box := get_theme_stylebox(state, &"Button")
	draw_style_box(box, rect)
	var at := rect.position + get_theme_stylebox(&"normal", &"Button").get_offset()
	var label := ChartText.fitted(self, _labels[index], line * WIDEST_LABEL_LINES)
	ChartText.draw(self, at, label, get_theme_color(ink, &"Button"))
	at.x += ChartText.width(self, label) + line * GAP_LINES
	ChartText.draw(self, at, ChartText.fitted(self, _notes[index], line * WIDEST_LABEL_LINES), _note_colors[index])
