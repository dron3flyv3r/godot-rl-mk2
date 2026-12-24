@tool
class_name RLRunSetupCard
extends RLRunGridCard
## How a run was set up: its algorithm and the rows its algorithm's summary holds (each algorithm and optimizer kind
## picks its own, so a new one shows with no edit here), the rows about the size of an update, and its seed. A note
## says why an update is bigger than Steps per update while the step floor made it so.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const UpdateSizeRows := preload("res://addons/godot_rl/editor/runs/live/update_size_rows.gd")

const ALGORITHM: String = UpdateSizeRows.CAPTIONS[UpdateSizeRows.RLRow.ALGORITHM]
const SEED := "Seed"
const UNKNOWN := "-"

## Says why the update is bigger than Steps per update, while the step floor made it so.
var floor_note: RLInfoBox
var _shown: RLRunEntry
var _summary_captions := PackedStringArray()


func title() -> String:
	return "Setup"


func order() -> int:
	return 20


func build_body(context: RLEditorContext) -> Control:
	var body := VBoxContainer.new()
	body.add_child(super(context))
	floor_note = RLInfoBox.new()
	floor_note.visible = false
	body.add_child(floor_note)
	return body


func show(entry: RLRunEntry) -> void:
	var description: RLRunDescription = entry.section(RLRunDescription)
	var captions := PackedStringArray(description.algorithm_summary.keys())
	if entry != _shown or captions != _summary_captions:
		grid.clear_rows()
		_shown = entry
		_summary_captions = captions
	set_or_remove(ALGORITHM, description.algorithm_label)
	for caption in captions:
		set_or_remove(caption, description.algorithm_summary[caption])
	var size: RLRunUpdateSize = entry.section(RLRunUpdateSize)
	if size.steps_per_update != null:
		UpdateSizeRows.show_in(grid, size)
	grid.set_value(SEED, str(description.seed) if description.seed != null else UNKNOWN)
	grid.arrange(UpdateSizeRows.ORDER, UpdateSizeRows.CAPTIONS)
	floor_note.visible = size.floor_raises_update()
	if floor_note.visible:
		floor_note.set_lines([RLInfoBox.RLLine.of(UpdateSizeRows.floor_note(size), RLInfoBox.RLTone.DIM)])
