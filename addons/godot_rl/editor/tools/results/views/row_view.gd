@tool
extends "res://addons/godot_rl/editor/tools/results/container_view.gd"
## Results side by side; where the page is too narrow the last ones go under the first.

const RowResult := preload("res://addons/godot_rl/editor/tools/results/row_result.gd")
const ColumnFlow := preload("res://addons/godot_rl/editor/ui/column_flow.gd")

const NARROWEST_PART_EM := 16.0


func _init() -> void:
	var flow := ColumnFlow.new()
	flow.min_column_em = NARROWEST_PART_EM
	box = flow
	add_child(box)


func _show_tree() -> void:
	show_views(tree[RowResult.RLKeys.ITEMS])
