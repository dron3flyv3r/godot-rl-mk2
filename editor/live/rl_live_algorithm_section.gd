@tool
class_name RLLiveAlgorithmSection
extends RLLiveSection
## What the run trains with: the algorithm and the few settings that tell runs apart, as the algorithm summarises them,
## then the rows about the size of an update (UpdateSizeRows).

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const UpdateSizeRows := preload("res://addons/godot_rl/editor/live/update_size_rows.gd")

const ALGORITHM: String = UpdateSizeRows.CAPTIONS[UpdateSizeRows.Row.ALGORITHM]

var grid: ValueGrid
## Says why the update is bigger than Steps per update, while the step floor made it so.
var floor_note: InfoBox
var _summary_captions := PackedStringArray()


func title() -> String:
	return "Algorithm"


func order() -> int:
	return 30


func build(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	floor_note = InfoBox.new()
	var column := VBoxContainer.new()
	column.add_child(grid)
	column.add_child(floor_note)
	return column


func is_relevant(run: LiveRun) -> bool:
	return not run.description().algorithm_label.is_empty()


func show_run(run: LiveRun) -> void:
	var description := run.description()
	var captions := PackedStringArray(description.algorithm_summary.keys())
	if captions != _summary_captions:
		grid.clear_rows()
		_summary_captions = captions
	grid.set_value(ALGORITHM, description.algorithm_label)
	for caption in captions:
		grid.set_value(caption, description.algorithm_summary[caption])
	var size: RLRunUpdateSize = run.section(RLRunUpdateSize)
	UpdateSizeRows.show_in(grid, size)
	grid.arrange(UpdateSizeRows.ORDER, UpdateSizeRows.CAPTIONS)
	floor_note.visible = size.floor_raises_update()
	if floor_note.visible:
		floor_note.set_lines([InfoBox.Line.of(UpdateSizeRows.floor_note(size), InfoBox.Tone.DIM)])
