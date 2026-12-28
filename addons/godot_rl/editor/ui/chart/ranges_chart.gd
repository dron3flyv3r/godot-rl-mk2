@tool
extends "res://addons/godot_rl/editor/ui/chart/track_chart.gd"
## A dot for each measured value and a line from the lowest to the highest that the true value most likely is, all on one axis.
## Preloaded, no class_name.

const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

const AXIS_STEPS := 4
const DOT_LINES := 0.26
const LINE_WIDTH := 2.0

## How a value at an end of the axis reads: (value: float) -> String.
var end_text := func(value: float) -> String: return str(value)
## What the axis never goes beyond, such as 0 and 1 for a share.
var limits := Vector2(-INF, INF)

var _values := PackedFloat32Array()
var _lows := PackedFloat32Array()
var _highs := PackedFloat32Array()
var _axis := Vector2(0.0, 1.0)


func show_ranges(labels: PackedStringArray, values: PackedFloat32Array, lows: PackedFloat32Array, highs: PackedFloat32Array, texts_: PackedStringArray) -> void:
	_values = values
	_lows = lows
	_highs = highs
	_axis = _axis_of_all()
	_show_rows(labels, texts_)


## The lowest and the highest value the tracks reach.
func axis() -> Vector2:
	return _axis


## Where a value is on a row's track, inside it whatever the value.
func point_of(row: int, value: float) -> Vector2:
	var track := track_rect(row)
	var room := _dot_radius()
	var along := clampf((value - _axis.x) / (_axis.y - _axis.x), 0.0, 1.0)
	return Vector2(lerpf(track.position.x + room, track.end.x - room, along), track.get_center().y)


func _dot_radius() -> float:
	return RLTheme.line_height(self, DOT_LINES)


func _draw_track(row: int, _track: Rect2) -> void:
	if not is_finite(_values[row]):
		return
	var color := row_color(row)
	if is_finite(_lows[row]) and is_finite(_highs[row]):
		draw_line(point_of(row, _lows[row]), point_of(row, _highs[row]), color, LINE_WIDTH)
	draw_circle(point_of(row, _values[row]), _dot_radius(), color)


func _axis_ends() -> PackedStringArray:
	return PackedStringArray([end_text.call(_axis.x), end_text.call(_axis.y)]) if row_count() > 0 else PackedStringArray()


## Round ends around every value and line.
func _axis_of_all() -> Vector2:
	var low := INF
	var high := -INF
	for value in _values + _lows + _highs:
		if is_finite(value):
			low = minf(low, value)
			high = maxf(high, value)
	if low > high:
		return Vector2(0.0, 1.0)
	if not ChartMath.are_apart(low, high):
		var margin := ChartMath.margin_of(low)
		low -= margin
		high += margin
	var step := ChartMath.tick_step(low, high, AXIS_STEPS)
	var ends := ChartMath.as_range(maxf(floorf(low / step) * step, limits.x), minf(ceilf(high / step) * step, limits.y))
	return ends if ends.y > ends.x else ChartMath.as_range(low, high)
