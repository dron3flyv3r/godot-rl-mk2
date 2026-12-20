@tool
extends "res://addons/godot_rl/editor/runs/charts/chart_frame.gd"
## One metric's chart: a card (ChartFrame) whose body is a line chart with one series per shown run. A card may also draw
## a companion metric beside it, dotted, one more series per run that has it (the big Episode reward chart draws the
## evaluation reward). The big chart and every small chart are the same card. Preloaded, no class_name.

const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")

## The metric the chart shows (an RLMetric name).
var metric_name: StringName
## A second metric drawn dotted on the same chart (an RLMetric name), or empty.
var companion_name: StringName
## The metric's group (RLMetric.MetricGroup), the Charts tab group it is shown in.
var group := RLMetric.MetricGroup.GAME
var chart := RLChart.new()
var series: Array[ChartSeries] = []


func _init(metric_name_: StringName, title_: String, hint := "", companion_name_ := &"") -> void:
	super(title_, hint)
	metric_name = metric_name_
	companion_name = companion_name_
	set_body(chart)


## True for the card's metric and its companion: the metrics it charts.
func charts(metric: StringName) -> bool:
	return metric == metric_name or (not companion_name.is_empty() and metric == companion_name)


## The lines drawn now, one per shown run (a new list after runs were shown or hidden).
func set_series(next: Array[ChartSeries]) -> void:
	series = next
	chart.set_series(next)


func data_changed() -> void:
	chart.data_changed()
