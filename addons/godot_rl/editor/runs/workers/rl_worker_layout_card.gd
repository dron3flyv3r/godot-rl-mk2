@tool
class_name RLWorkerLayoutCard
extends RLWorkersCard
## The Layout card of the Workers tab: the layout and where it came from, what held it back, what a restart dropped
## (WorkerLayoutPanel).

const WorkerLayoutPanel := preload("res://addons/godot_rl/editor/runs/workers/worker_layout_panel.gd")

var panel: WorkerLayoutPanel


func title() -> String:
	return "Layout"


func order() -> int:
	return 10


func icon_name() -> StringName:
	return &"Groups"


func build_body(context: RLEditorContext) -> Control:
	panel = WorkerLayoutPanel.new(context)
	return panel


func show(entry: RunEntry) -> void:
	panel.show_entry(entry)
