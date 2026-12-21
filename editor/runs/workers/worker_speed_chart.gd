@tool
extends VBoxContainer
## The body of the "Steps per second by worker" card of the Workers tab (RLWorkerSpeedCard): one stacked line per
## worker, from the run's own WorkerSpeeds (RunEntry.worker_speeds, fed by every report of the run whatever is on
## screen), CHART_LINES text lines tall. Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The chart's height in text lines.
const CHART_LINES := 9.0
const SERIES_LABEL := "worker %d"

var chart := RLChart.new()
var series: Array[ChartSeries] = []

var _shown: RunEntry
var _ids := PackedInt32Array()


func _init() -> void:
	chart.axis = MetricSeries.Axis.TIME
	chart.stacking = RLChart.Stacking.STACKED
	chart.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(chart)


## Draws the workers' speeds of `entry`: the lines again for another run or another set of workers, else the new
## points.
func show_entry(entry: RunEntry) -> void:
	var ids := entry.worker_speeds.ids()
	if entry == _shown and ids == _ids:
		chart.data_changed()
		return
	_shown = entry
	_ids = ids
	var next: Array[ChartSeries] = []
	for id in ids:
		next.append(ChartSeries.of(SERIES_LABEL % id, RLTheme.run(chart, maxi(id - 1, 0)), entry.worker_speeds.lines[id]))
	series = next
	chart.set_series(series)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var height := RLTheme.line_height(self, CHART_LINES)
		if chart.custom_minimum_size.y != height:
			chart.custom_minimum_size.y = height
