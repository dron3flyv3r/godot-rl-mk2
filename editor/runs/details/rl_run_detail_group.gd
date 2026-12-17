@tool
@abstract
class_name RLRunDetailGroup
extends RLEditorView
## One group of rows in the run details of the Runs page (what a run reached, how it was set up, the files it kept),
## shown below the run's actions in order() with a line between groups. A new group is one new class_name file. Its
## rows are made once and only their text changes, so a live run's numbers move without rebuilding anything.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

## The group's rows; the details page places it. Made when first asked for, so a group that is made and never shown owns
## no node.
var grid: ValueGrid:
	get:
		if _grid == null:
			_grid = ValueGrid.new()
		return _grid

var _grid: ValueGrid


## True: filled again on every live update of a training run. False: only when another run is chosen.
func follows_live_run() -> bool:
	return true


## Shows `entry` in the rows.
@abstract func fill(context: RLEditorContext, entry: RunEntry) -> void


## Shows nothing (no run chosen).
func clear() -> void:
	grid.clear_rows()


## A row with `value`, or no row for an empty value.
func set_or_remove(caption: String, value: String) -> void:
	if value.is_empty():
		grid.remove_row(caption)
	else:
		grid.set_value(caption, value)
