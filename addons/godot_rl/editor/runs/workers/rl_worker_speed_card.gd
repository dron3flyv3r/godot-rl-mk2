@tool
class_name RLWorkerSpeedCard
extends RLWorkersCard
## The "Steps per second by worker" card of the Workers tab: one stacked line per worker (WorkerSpeedChart). Hidden while
## the layout is measured.

const RLWorkerSpeedChart := preload("res://addons/godot_rl/editor/runs/workers/worker_speed_chart.gd")
const WorkerSpeeds := preload("res://addons/godot_rl/editor/runs/live/worker_speeds.gd")

const HINT := "stacked · from the workers' heartbeats"

var speed_chart: RLWorkerSpeedChart


func title() -> String:
	return WorkerSpeeds.TITLE


func hint() -> String:
	return HINT


func order() -> int:
	return 20


func build_body(_context: RLEditorContext) -> Control:
	speed_chart = RLWorkerSpeedChart.new()
	return speed_chart


func is_relevant(entry: RLRunEntry) -> bool:
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	return not workers.rows.is_empty() and not workers.calibrating


func show(entry: RLRunEntry) -> void:
	speed_chart.show_entry(entry)
