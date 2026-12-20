@tool
@abstract
class_name RLRunGridCard
extends RLRunCard
## A card of caption and value rows (Results, Setup, Scene, Files, ...). Its grid is made in build(); rows are added
## the first time a caption is given and later only change their text.

const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const EntryReading := preload("res://addons/godot_rl/editor/runs/cards/entry_reading.gd")

var grid: ValueGrid


func build(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


## A row with `value`, or no row for an empty value.
func set_or_remove(caption: String, value: String, tooltip := "") -> void:
	if value.is_empty():
		grid.remove_row(caption)
	else:
		grid.set_value(caption, value, tooltip)
