@tool
extends "res://addons/godot_rl/editor/common/metric_series.gd"
## A line's points with an x of their own (no training steps and no wall time), for a chart with has_times off. Only
## finite points are kept, in ascending x. Preloaded, no class_name.

## The points left out because their x or value is not a finite number.
var left_out := 0

var _xs := PackedFloat64Array()


func _init() -> void:
	super(null)


func show_points(x: PackedFloat32Array, y: PackedFloat32Array) -> void:
	_xs.clear()
	values.clear()
	var count := mini(x.size(), y.size())
	var ascending := true
	for i in count:
		if is_finite(x[i]) and is_finite(y[i]):
			ascending = ascending and (_xs.is_empty() or _xs[_xs.size() - 1] <= x[i])
			_xs.append(x[i])
			values.append(y[i])
	left_out = count - values.size()
	if not ascending:
		_sort()


func xs(_axis: RLAxis) -> PackedFloat64Array:
	return _xs


func x_at(i: int, _axis: RLAxis) -> float:
	return _xs[i]


func _sort() -> void:
	var points := []
	for i in _xs.size():
		points.append([_xs[i], i, values[i]])
	points.sort()
	for i in points.size():
		_xs[i] = points[i][0]
		values[i] = points[i][2]
