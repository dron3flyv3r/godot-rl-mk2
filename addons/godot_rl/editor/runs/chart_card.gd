@tool
extends "res://addons/godot_rl/editor/runs/charts/chart_frame.gd"
## One metric's chart: a card (ChartFrame) whose body is a line chart with one series per shown run. A card may also draw
## a companion metric beside it, dotted, one more series per run that has it (the big Episode reward chart draws the
## evaluation reward). The big chart and every small chart are the same card. Preloaded, no class_name.

const RLChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")

## The metric the chart shows.
var metric: RLMetric
## A second metric drawn dotted on the same chart, or null.
var companion: RLMetric
var chart := RLChart.new()
## The metric's group (RLMetric.RLMetricGroup), the Charts tab group the card is shown in.
var group: RLMetric.RLMetricGroup:
	get:
		return metric.group
## The lines drawn now, one per shown run.
var series: Array[RLChartSeries]:
	get:
		return chart.series()


func _init(metric_: RLMetric, title_: String, hint := "", companion_: RLMetric = null) -> void:
	super(title_, hint)
	metric = metric_
	companion = companion_
	set_body(chart)


## True for the card's metric and its companion: the metrics it charts.
func charts(metric_name: StringName) -> bool:
	return metric_name == metric.name or (companion != null and metric_name == companion.name)
