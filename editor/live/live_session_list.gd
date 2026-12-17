@tool
extends VBoxContainer
## The Live page's sidebar: a row for each session that trains (its behavior, its share done, a dot while it runs), in the
## run's colour (the run library's, so the run has it on every page), and a line saying so when there is none. Clicking a row chooses the session the page shows. The rows are
## made when the set of sessions changes; after that only their text changes. Preloaded, no class_name.

const RunRow := preload("res://addons/godot_rl/editor/ui/run_row.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")
const LiveText := preload("res://addons/godot_rl/editor/live/live_text.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")

## A session's row was clicked: its behavior.
signal chosen(behavior: String)

const TITLE := "Training now"
const NONE := "Nothing is training."
const BEHAVIOR_META := &"behavior"

var header := SectionHeader.new(TITLE)
var none_label := Label.new()
var rows: Array[RunRow] = []

var _list := VBoxContainer.new()
var _group := ButtonGroup.new()


func _init() -> void:
	add_child(header)
	none_label.text = NONE
	none_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(none_label)
	add_child(_list)


## Shows `runs`, `selected` among them chosen, each in the colour `library` gives its run.
func set_runs(runs: Array[LiveRun], selected: String, library: RunLibrary) -> void:
	none_label.visible = runs.is_empty()
	if not _same_behaviors(runs):
		_rebuild(runs)
	for i in runs.size():
		var progress := runs[i].progress()
		rows[i].set_run(runs[i].behavior(), RLTheme.run(self, library.color_index_of_folder(runs[i].folder())), LiveText.percent(progress) if progress.budget != null else "")
		rows[i].set_live(runs[i].is_active())
		rows[i].set_pressed_no_signal(runs[i].behavior() == selected)


func _same_behaviors(runs: Array[LiveRun]) -> bool:
	if runs.size() != rows.size():
		return false
	for i in runs.size():
		if rows[i].get_meta(BEHAVIOR_META) != runs[i].behavior():
			return false
	return true


func _rebuild(runs: Array[LiveRun]) -> void:
	for row in rows:
		_list.remove_child(row)
		row.queue_free()
	rows.clear()
	for run in runs:
		var row := RunRow.new()
		row.button_group = _group
		row.swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.set_meta(BEHAVIOR_META, run.behavior())
		row.tooltip_text = run.behavior()
		var behavior := run.behavior()
		row.pressed.connect(func() -> void: chosen.emit(behavior))
		_list.add_child(row)
		rows.append(row)
