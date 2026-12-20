@tool
extends Control
## A small filled circle in `color`, `diameter_em` font sizes across, centred in its box: a status light beside a word.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

var color := Color.WHITE:
	set(value):
		color = value
		queue_redraw()
var diameter_em := 6.0 / 14.0:
	set(value):
		diameter_em = value
		update_minimum_size()


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	size_flags_vertical = Control.SIZE_SHRINK_CENTER


func diameter() -> float:
	return RLTheme.font_size(self) * diameter_em


func _get_minimum_size() -> Vector2:
	var side := diameter()
	return Vector2(side, side)


func _draw() -> void:
	draw_circle(size * 0.5, diameter() * 0.5, color, true, -1.0, true)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		update_minimum_size()
		queue_redraw()
