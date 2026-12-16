@tool
extends RefCounted
## One line of a chart: its label and colour (a run's colour from RLTheme.run) and its points, a MetricSeries (steps,
## times and values; the chart reads whichever axis it shows). The data is the series the metrics reader fills, so
## new points show after the chart's data_changed(). Preloaded, no class_name.

const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")

var label := ""
var color := Color()
var data: MetricSeries
## Hidden series keep their place (and colour) but are not drawn.
var shown := true


static func of(label_: String, color_: Color, data_: MetricSeries) -> RefCounted:
	var series: RefCounted = load("res://addons/godot_rl/editor/ui/chart/chart_series.gd").new()
	series.label = label_
	series.color = color_
	series.data = data_
	return series
