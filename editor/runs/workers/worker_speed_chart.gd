@tool
extends VBoxContainer
## The "Steps per second by worker" chart of the Workers tab: one stacked line per worker, a point for every status the
## run reports (the workers' heartbeats reach the editor in it). The points are kept while the tab lives and start
## again with another run. Hidden while the layout is measured. Preloaded, no class_name.

const LiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")
const ChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const TITLE := "Steps per second by worker"
const HINT := "stacked · from the workers' heartbeats"
const SERIES_LABEL := "worker %d"

var card: ChartCard
## Worker id -> its points.
var lines := {}

## The metric the chart shows (it is not one a run writes: the points come from the workers' heartbeats).
var _metric := RLMetric.new(&"workers/steps_per_second", RLMetric.MetricGroup.PERFORMANCE, RLMetric.MetricFormat.COUNT, RLMetric.Reduce.MEAN, TITLE)
var _folder := ""
var _last_step := -1
var _last_ids := PackedInt32Array()


func _init() -> void:
	card = ChartCard.new(_metric, TITLE, HINT)
	card.chart.axis = MetricSeries.Axis.TIME
	card.chart.stacking = RLChart.Stacking.STACKED
	card.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(card)


func show_run(run: LiveRun) -> void:
	var workers: RLRunWorkers = run.section(RLRunWorkers)
	visible = not workers.rows.is_empty() and not workers.calibrating
	if run.folder() != _folder:
		_folder = run.folder()
		_last_step = -1
		_last_ids = PackedInt32Array()
		lines.clear()
		card.chart.set_series([] as Array[ChartSeries])
	var progress := run.progress()
	if workers.rows.is_empty() or progress.steps == _last_step:
		return
	_last_step = progress.steps
	for row in workers.rows:
		if not lines.has(row.id):
			lines[row.id] = MetricSeries.new(_metric)
		(lines[row.id] as MetricSeries).append(progress.steps, progress.elapsed_seconds, row.steps_per_second)
	_follow_workers()


func _follow_workers() -> void:
	var ids := PackedInt32Array(lines.keys())
	ids.sort()
	if ids == _last_ids:
		card.chart.data_changed()
		return
	_last_ids = ids
	var series: Array[ChartSeries] = []
	for id in ids:
		series.append(ChartSeries.of(SERIES_LABEL % id, RLTheme.run(card, maxi(id - 1, 0)), lines[id]))
	card.chart.set_series(series)
