@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A result with a C# view of its own (an RLResultView), which the open tool gives as a control. A newer result gets a new
## control; the old one may be the one that asked for it, so it is freed after its signal. The tool's bridge may free either first, before a build.

const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")


func _show_tree() -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()
	var control := source.own_result(tree[ResultTree.RLKeys.HELD])
	if control != null:
		control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		add_child(control)
