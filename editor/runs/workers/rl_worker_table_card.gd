@tool
class_name RLWorkerTableCard
extends RLWorkersCard
## The Workers card of the Workers tab: every worker in a full-width table (WorkerTablePanel), with the round or the
## learner's update as its hint. Hidden before the first worker reports.

const WorkerTablePanel := preload("res://addons/godot_rl/editor/runs/workers/worker_table_panel.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")

var panel: WorkerTablePanel

var _hint := ""


func title() -> String:
	return "Workers"


func hint() -> String:
	return _hint


func order() -> int:
	return 30


func build_body(_context: RLEditorContext) -> Control:
	panel = WorkerTablePanel.new()
	return panel


func is_relevant(entry: RunEntry) -> bool:
	return not (entry.section(RLRunWorkers) as RLRunWorkers).rows.is_empty()


func show(entry: RunEntry) -> void:
	var workers: RLRunWorkers = entry.section(RLRunWorkers)
	_hint = "" if workers.calibrating else WorkerWords.round_line(workers)
	panel.show_entry(entry)
