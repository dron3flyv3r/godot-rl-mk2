@tool
extends Control
## A run's colour square: outlined in the colour always, filled while the run is shown in the charts. Clicking it
## flips that. One that stands for several runs is half filled while only some are shown. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal toggled(shown: bool)

var color := Color():
	set(value):
		color = value
		queue_redraw()
var shown := true:
	set(value):
		shown = value
		queue_redraw()
## Only some of what it stands for is shown; a click hides those.
var is_partial := false:
	set(value):
		is_partial = value
		queue_redraw()


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND


func _get_minimum_size() -> Vector2:
	var side := RLTheme.line_height(self, 0.8)
	return Vector2(side, side)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		shown = not shown
		toggled.emit(shown)
		accept_event()


func _draw() -> void:
	var side := minf(size.x, size.y)
	var box := Rect2((size - Vector2(side, side)) * 0.5, Vector2(side, side)).grow(-1.0)
	if shown:
		draw_rect(Rect2(box.position, box.size * Vector2(0.5 if is_partial else 1.0, 1.0)), color)
	draw_rect(box, color, false, 1.5)
