@tool
extends Control
## A thin bar showing where a value (or a stretch of values) sits within a declared range: a dark track with a fill
## from one value to another. A value outside the range, or not a number, draws in the editor's warning colour with an
## outline. It redraws only when what it shows changes. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
## Width and height in text lines.
const WIDTH_LINES := 5.0
const HEIGHT_LINES := 0.5

var _from_fraction := 0.0
var _to_fraction := 0.0
var _out_of_range := false


## Fills from `from` to `to` on the track `low` ... `high`.
func set_fill(from: float, to: float, low: float, high: float) -> void:
	var finite := is_finite(from) and is_finite(to)
	var out := not finite or from < low or to < low or from > high or to > high
	var span := high - low
	var drawable := finite and span > 0.0
	var from_fraction := clampf((from - low) / span, 0.0, 1.0) if drawable else 0.0
	var to_fraction := clampf((to - low) / span, 0.0, 1.0) if drawable else 0.0
	if from_fraction == _from_fraction and to_fraction == _to_fraction and out == _out_of_range:
		return
	_from_fraction = from_fraction
	_to_fraction = to_fraction
	_out_of_range = out
	queue_redraw()


func is_out_of_range() -> bool:
	return _out_of_range


## The filled part of the track as fractions from 0 to 1 (start, end).
func fill_fractions() -> Vector2:
	return Vector2(minf(_from_fraction, _to_fraction), maxf(_from_fraction, _to_fraction))


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var size_ := Vector2(RLTheme.line_height(self, WIDTH_LINES), RLTheme.line_height(self, HEIGHT_LINES))
		if custom_minimum_size != size_:
			custom_minimum_size = size_
		queue_redraw()


func _draw() -> void:
	var track := Rect2(Vector2.ZERO, size)
	draw_rect(track, RLTheme.field(self))
	var fill := fill_fractions()
	var color := RLTheme.warning(self) if _out_of_range else RLTheme.accent(self)
	draw_rect(Rect2(size.x * fill.x, 0.0, size.x * (fill.y - fill.x), size.y), color)
	if _out_of_range:
		draw_rect(track, RLTheme.warning(self), false)
