@tool
extends ConfirmationDialog
## The list a Resume from checkpoint entry shows: the runs of the scene that kept a checkpoint (newest first), one row for
## all behaviors of a run, because they go on together, and under
## each the checkpoints to go on from: its newest, which goes on in the same run, and its long-term ones, which start a
## new run. The button and the note say which it is. Confirming emits chosen(checkpoint). Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunCheckpoint := preload("res://addons/godot_rl/editor/common/run_checkpoint.gd")
const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const CheckpointWords := preload("res://addons/godot_rl/editor/runs/checkpoint_words.gd")

const MARGIN := 8

enum RLColumn { NAME, VALUE }

signal chosen(checkpoint: RLRunCheckpoint)

var tree := Tree.new()
var note := RLInfoBox.new()


func _init() -> void:
	title = "Resume from checkpoint"
	min_size = Vector2i(620, 340)
	tree.columns = RLColumn.size()
	tree.hide_root = true
	tree.set_column_expand(RLColumn.VALUE, false)
	tree.set_column_custom_minimum_width(RLColumn.VALUE, 150)
	tree.select_mode = Tree.SELECT_ROW
	tree.size_flags_vertical = Control.SIZE_EXPAND_FILL
	tree.item_selected.connect(_show_choice)
	tree.item_activated.connect(_confirm)
	note.wraps = false
	var column := VBoxContainer.new()
	column.add_theme_constant_override(&"separation", MARGIN)
	column.add_child(tree)
	column.add_child(note)
	add_child(column)
	confirmed.connect(_confirm)


## Lists `runs` (those with a checkpoint, a folder for each behavior); the newest checkpoint of the first is chosen, and only that run is open.
func set_runs(runs: Array[RLRunFolder]) -> void:
	tree.clear()
	var root := tree.create_item()
	var behaviors_of := {}
	for run in runs:
		behaviors_of.get_or_add(run.run_path(), [] as Array[RLRunFolder]).append(run)
	for behaviors: Array[RLRunFolder] in behaviors_of.values():
		_add_run(root, behaviors)
	if not runs.is_empty():
		root.get_first_child().get_first_child().select(RLColumn.NAME)
	_show_choice()


func selected_checkpoint() -> RLRunCheckpoint:
	var item := tree.get_selected()
	return item.get_metadata(RLColumn.NAME) if item != null else null


func _add_run(root: TreeItem, behaviors: Array[RLRunFolder]) -> void:
	var run := behaviors[0]
	var is_alone := behaviors.size() == 1
	var names := ", ".join(behaviors.map(func(behavior: RLRunFolder) -> String: return behavior.behavior))
	var reward: Variant = (run.section(RLRunProgress) as RLRunProgress).reward
	var item := _add_row(root, "%s · %s" % [run.run_path().get_file(), names], "reward %.2f" % float(reward) if is_alone and reward != null else "")
	item.set_tooltip_text(RLColumn.NAME, run.run_path())
	for column: int in RLColumn.values():
		item.set_selectable(column, false)
	item.collapsed = item != root.get_first_child()
	for checkpoint: RLRunCheckpoint in RLRunCheckpoint.starts_of(run):
		var label := CheckpointWords.label(checkpoint, CheckpointWords.NEWEST) if is_alone else CheckpointWords.kind(checkpoint, CheckpointWords.NEWEST)
		var row := _add_row(item, label, CheckpointWords.trained(checkpoint))
		row.set_metadata(RLColumn.NAME, checkpoint)


func _add_row(parent: TreeItem, text: String, value: String) -> TreeItem:
	var item := tree.create_item(parent)
	item.set_text(RLColumn.NAME, text)
	item.set_text(RLColumn.VALUE, value)
	item.set_text_alignment(RLColumn.VALUE, HORIZONTAL_ALIGNMENT_RIGHT)
	return item


func _show_choice() -> void:
	var checkpoint := selected_checkpoint()
	get_ok_button().disabled = checkpoint == null
	ok_button_text = CheckpointWords.action(checkpoint)
	var lines: Array[RLInfoBox.RLLine] = []
	if checkpoint != null:
		lines.append(RLInfoBox.RLLine.of(CheckpointWords.what_it_does(checkpoint)))
	note.set_lines(lines)


func _confirm() -> void:
	var checkpoint := selected_checkpoint()
	if checkpoint != null:
		chosen.emit(checkpoint)
		hide()
