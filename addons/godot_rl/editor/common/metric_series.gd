@tool
extends RefCounted
## One metric's points from a metrics file, in the order they were written: the step, the wall time (seconds since
## the run began, across resumes) and the value. Preloaded, no class_name.

## The x of a point: the training step or the wall time.
enum RLAxis { STEPS, TIME }

var metric: RLMetric
var steps := PackedInt64Array()
var times := PackedFloat64Array()
var values := PackedFloat32Array()


func _init(metric_: RLMetric) -> void:
	metric = metric_


func size() -> int:
	return values.size()


func is_empty() -> bool:
	return values.is_empty()


## The x of point i on an axis.
func x_at(i: int, axis: RLAxis) -> float:
	return float(steps[i]) if axis == RLAxis.STEPS else times[i]


## The x of every point on an axis, ascending.
func xs(axis: RLAxis) -> PackedFloat64Array:
	if axis == RLAxis.TIME:
		return times
	var found := PackedFloat64Array()
	found.resize(steps.size())
	for i in steps.size():
		found[i] = steps[i]
	return found


## The newest value, or null before the first point.
func last() -> Variant:
	if values.is_empty():
		return null
	return values[values.size() - 1]


func append(step: int, time: float, value: float) -> void:
	steps.append(step)
	times.append(time)
	values.append(value)


func clear() -> void:
	steps.clear()
	times.clear()
	values.clear()
