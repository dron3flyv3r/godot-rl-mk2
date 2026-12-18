@tool
class_name RLLiveWorkerSpeedSection
extends RLLiveSection
## The "Steps/s by worker" chart under the live charts: one stacked line per worker, a point for every status the run reports (the
## workers' heartbeats reach the editor in it). The points are kept here while the page runs and start again with
## another run. Shown only for a run with workers that are not being calibrated.

const ChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")
const RLChart := preload("res://addons/godot_rl/editor/ui/chart/rl_chart.gd")
const ChartSeries := preload("res://addons/godot_rl/editor/ui/chart/chart_series.gd")
const MetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/live/worker_words.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const TITLE := "Steps/s by worker"
const HINT := "stacked · from the workers' heartbeats"
const METRIC_NAME := &"workers/steps_per_second"

var card: ChartCard
## Worker id -> its points.
var lines := {}

var _metric := RLMetric.new(METRIC_NAME, RLMetric.MetricGroup.PERFORMANCE, RLMetric.MetricFormat.COUNT, RLMetric.Reduce.MEAN, TITLE)
var _folder := ""
var _last_step := -1
var _last_ids := PackedInt32Array()


func title() -> String:
	return TITLE


func order() -> int:
	return 10


func place() -> Place:
	return Place.MAIN


func heading() -> String:
	return ""


func is_relevant(run: LiveRun) -> bool:
	var workers: RLRunWorkers = run.section(RLRunWorkers)
	return not workers.rows.is_empty() and not workers.calibrating


func build(_context: RLEditorContext) -> Control:
	card = ChartCard.new(METRIC_NAME, TITLE, HINT)
	card.chart.axis = MetricSeries.Axis.TIME
	card.chart.stacking = RLChart.Stacking.STACKED
	card.size_flags_vertical = Control.SIZE_EXPAND_FILL
	return card


func show_run(run: LiveRun) -> void:
	if run.folder() != _folder:
		_folder = run.folder()
		_last_step = -1
		lines.clear()
		card.set_series([] as Array[ChartSeries])
	var workers: RLRunWorkers = run.section(RLRunWorkers)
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
		card.data_changed()
		return
	_last_ids = ids
	var series: Array[ChartSeries] = []
	for id in ids:
		series.append(ChartSeries.of("worker %d" % id, RLTheme.run(card, maxi(id - 1, 0)), lines[id]))
	card.set_series(series)
