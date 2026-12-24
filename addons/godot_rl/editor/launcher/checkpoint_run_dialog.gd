@tool
extends ConfirmationDialog
## The list a Resume from checkpoint entry shows: the runs of the scene that kept a checkpoint (newest first, each with
## its behavior, update and recent reward); choosing one and confirming emits chosen(run). Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

signal chosen(run: RLRunFolder)

var list := ItemList.new()
var _runs: Array[RLRunFolder] = []


func _init() -> void:
	title = "Resume from checkpoint"
	ok_button_text = "Resume"
	min_size = Vector2i(520, 260)
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.item_activated.connect(func(_index: int) -> void: _confirm())
	list.item_selected.connect(func(_index: int) -> void: get_ok_button().disabled = false)
	add_child(list)
	confirmed.connect(_confirm)


## Lists `runs` (those with a checkpoint); the first is selected.
func set_runs(runs: Array[RLRunFolder]) -> void:
	_runs = runs
	list.clear()
	for run in runs:
		var progress: RLRunProgress = run.section(RLRunProgress)
		var reward := "" if progress.reward == null else " · reward %.2f" % float(progress.reward)
		var index := list.add_item("%s · %s%s" % [LaunchLabels.run_label(run), run.behavior, reward])
		list.set_item_tooltip(index, run.path)
	if not runs.is_empty():
		list.select(0)
	get_ok_button().disabled = runs.is_empty()


func selected_run() -> RLRunFolder:
	var chosen_items := list.get_selected_items()
	return _runs[chosen_items[0]] if not chosen_items.is_empty() else null


func _confirm() -> void:
	var run := selected_run()
	if run != null:
		chosen.emit(run)
		hide()
