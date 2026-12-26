@tool
extends "res://addons/godot_rl/editor/tools/results/container_view.gd"
## Results one under the other.

const ColumnResult := preload("res://addons/godot_rl/editor/tools/results/column_result.gd")


func _init() -> void:
	box = VBoxContainer.new()
	box.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(box)


func _show_tree() -> void:
	show_views(tree[ColumnResult.RLKeys.ITEMS])
	fill_height(any_fills_height())
