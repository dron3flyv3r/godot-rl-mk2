@tool
class_name RLWorkersTab
extends RLRunTab
## The Workers tab of a run that trains in several processes: the Layout card (the layout, where it came from, what
## held it back), the steps per second of each worker over time, and every worker in a full-width table. Shown only
## while the run's game reports workers.

const WorkerLayoutPanel := preload("res://addons/godot_rl/editor/runs/workers/worker_layout_panel.gd")
const WorkerSpeedChart := preload("res://addons/godot_rl/editor/runs/workers/worker_speed_chart.gd")
const WorkerTablePanel := preload("res://addons/godot_rl/editor/runs/workers/worker_table_panel.gd")

var layout: WorkerLayoutPanel
var speed: WorkerSpeedChart
var workers: WorkerTablePanel


func title() -> String:
	return "Workers"


func order() -> int:
	return 20


func icon_name() -> StringName:
	return &"Groups"


func is_relevant(entry: RunEntry) -> bool:
	return entry != null and entry.live != null and (entry.live.section(RLRunWorkers) as RLRunWorkers).has_workers()


func build(context: RLEditorContext, _runs: RunSet) -> Control:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var column := VBoxContainer.new()
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	layout = WorkerLayoutPanel.new(context)
	speed = WorkerSpeedChart.new()
	workers = WorkerTablePanel.new()
	for part: Control in [layout, speed, workers]:
		column.add_child(part)
	scroll.add_child(column)
	return scroll


func show_run(entry: RunEntry) -> void:
	if not is_relevant(entry):
		return
	for part in [layout, speed, workers]:
		part.show_run(entry.live)
