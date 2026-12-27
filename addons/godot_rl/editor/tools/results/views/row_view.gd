@tool
extends "res://addons/godot_rl/editor/tools/results/container_view.gd"
## Results side by side, each as wide as its share; where the page is too narrow the last ones go under the first.

const RowResult := preload("res://addons/godot_rl/editor/tools/results/row_result.gd")
const RLColumnFlow := preload("res://addons/godot_rl/editor/ui/column_flow.gd")

const GAP_EM := 0.75


func _init() -> void:
	var flow := RLColumnFlow.new()
	flow.gap_em = GAP_EM
	box = flow
	add_child(box)


func _show_tree() -> void:
	show_views(tree[RowResult.RLKeys.ITEMS])
	var flow := box as RLColumnFlow
	flow.shares = tree[RowResult.RLKeys.SHARES]
	flow.narrowest_em = PackedFloat32Array(views().map(func(view: RLResultViews.RLResultView) -> float: return view.narrowest_em()))
	flow.min_column_em = narrowest_em()
