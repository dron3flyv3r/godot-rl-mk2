@tool
extends RefCounted
## How a value of a result reads: in the metric's format; a plain number, or one too large for its format, with four digits.
## Values shown together have two decimals where that says enough. Preloaded, no class_name.

const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")

const TWO_DECIMALS := "%.2f"
## Two decimals say enough of values whose largest is in between.
const LEAST_FOR_DECIMALS := 0.1
const MOST_FOR_DECIMALS := 1000.0


## Values that are compared with each other, such as those beside the bars of one chart: plain numbers all have two decimals, unless
## the largest of them is too small or too large for that.
static func of_all(values: PackedFloat32Array, format: RLMetric.RLMetricFormat) -> PackedStringArray:
	var most := 0.0
	for value in values:
		most = maxf(most, absf(value)) if is_finite(value) else most
	var has_decimals := format == RLMetric.RLMetricFormat.NUMBER and most >= LEAST_FOR_DECIMALS and most < MOST_FOR_DECIMALS
	var texts := PackedStringArray()
	for value in values:
		texts.append(TWO_DECIMALS % value if has_decimals and is_finite(value) else of(value, format))
	return texts


static func of(value: float, format: RLMetric.RLMetricFormat) -> String:
	if format == RLMetric.RLMetricFormat.NUMBER or not (absf(value) < ChartMath.LARGEST_IN_MILLIONS):
		return NumberText.short(value)
	return LiveText.metric_value(value, format)
