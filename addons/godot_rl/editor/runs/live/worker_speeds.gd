@tool
extends RefCounted
## How fast each worker of a run trained over time, as its game reported it: one series per worker, a point for every
## report with new steps (the workers' heartbeats reach the editor in it). Kept by the run's RunEntry from every report
## that arrives, whatever is on screen, so a chart of it has no gap. Preloaded, no class_name.

const RLLiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")
const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")

const METRIC_NAME := &"workers/steps_per_second"
const TITLE := "Steps per second by worker"

static var metric := RLMetric.new(METRIC_NAME, RLMetric.RLMetricGroup.PERFORMANCE, RLMetric.RLMetricFormat.COUNT, RLMetric.RLReduce.MEAN, TITLE)

## Worker id -> its points.
var lines := {}

var _last_step := -1


## Adds the workers' speeds of `report` when it has steps the series do not; true when it added any.
func record(report: RLLiveRun) -> bool:
	var workers: RLRunWorkers = report.section(RLRunWorkers)
	var progress := report.progress()
	if workers.rows.is_empty() or progress.steps == _last_step:
		return false
	_last_step = progress.steps
	for row in workers.rows:
		if not lines.has(row.id):
			lines[row.id] = RLMetricSeries.new(metric)
		(lines[row.id] as RLMetricSeries).append(progress.steps, progress.elapsed_seconds, row.steps_per_second)
	return true


## The workers' ids, lowest first.
func ids() -> PackedInt32Array:
	var found := PackedInt32Array(lines.keys())
	found.sort()
	return found
