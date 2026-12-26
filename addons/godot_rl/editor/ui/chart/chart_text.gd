@tool
extends RefCounted
## Text drawn in a chart: its width in the editor's font, and cut short with an ellipsis where the room ends. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const ELLIPSIS := "…"
## A room that was measured for a text comes back a hair smaller after adding and taking away the gaps beside it.
const HAIR := 0.5


static func width(control: Control, text: String) -> float:
	if text.is_empty():
		return 0.0
	return RLTheme.font(control).get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, RLTheme.font_size(control)).x


static func widest(control: Control, texts: PackedStringArray) -> float:
	var most := 0.0
	for text in texts:
		most = maxf(most, width(control, text))
	return most


## `text`, or as much of its start as fits in `room` pixels with an ellipsis after it.
static func fitted(control: Control, text: String, room: float) -> String:
	if width(control, text) <= room + HAIR:
		return text
	var fits := 0
	var too_long := text.length()
	while too_long - fits > 1:
		@warning_ignore("integer_division")
		var middle := (fits + too_long) / 2
		if width(control, text.left(middle) + ELLIPSIS) <= room:
			fits = middle
		else:
			too_long = middle
	return text.left(fits).strip_edges(false, true) + ELLIPSIS if fits > 0 else ""


## Draws `text` with the top of its line at `top_left`.
static func draw(control: Control, top_left: Vector2, text: String, color: Color) -> void:
	var font := RLTheme.font(control)
	var size := RLTheme.font_size(control)
	control.draw_string(font, top_left + Vector2(0.0, font.get_ascent(size)), text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, color)
