@tool
extends RefCounted
## Which metrics never change: a metric whose every point, in every run shown, has one value (a buffer size, a fixed
## learning rate) is a line of text, not a chart. Each series is read once and then only as it grows, so asking again
## after new points costs only the new points. Preloaded, no class_name.

const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")

## MetricSeries -> what its points read so far.
var _seen := {}


## The one value every point of `series` has (a float), or null when two differ or there is no point.
func value_of(series: Array[RLMetricSeries]) -> Variant:
	var common: Variant = null
	for each in series:
		var value: Variant = _value_of(each)
		if value == null or (common != null and not is_equal_approx(value, common)):
			return null
		common = value
	return common


func _value_of(series: RLMetricSeries) -> Variant:
	var reading: RLReading = _seen.get(series)
	if reading == null or series.size() < reading.read:
		reading = RLReading.new()
		_seen[series] = reading
	while reading.read < series.size() and reading.constant:
		var value := series.values[reading.read]
		if reading.read == 0:
			reading.value = value
		elif not is_equal_approx(value, reading.value):
			reading.constant = false
		reading.read += 1
	if reading.constant and reading.read > 0:
		return reading.value
	return null


## How far a series was read and whether its points so far share one value.
class RLReading:
	extends RefCounted
	var read := 0
	var value := 0.0
	var constant := true
