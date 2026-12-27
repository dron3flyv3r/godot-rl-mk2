@tool
extends RefCounted
## How a value of a result reads: in the metric's format; a plain number, or one too large for its format, with four digits.
## Preloaded, no class_name.

const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")


static func of(value: float, format: RLMetric.RLMetricFormat) -> String:
	if format == RLMetric.RLMetricFormat.NUMBER or not (absf(value) < ChartMath.LARGEST_IN_MILLIONS):
		return NumberText.short(value)
	return LiveText.metric_value(value, format)
