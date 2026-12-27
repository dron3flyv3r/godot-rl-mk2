@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A view with items that set an option of the tool. Preloaded, no class_name.

const ItemPicker := preload("res://addons/godot_rl/editor/tools/results/item_picker.gd")

var picker := ItemPicker.new()


func _process(delta: float) -> void:
	picker.tick(delta)


func _on_picked(item: int, more_may_follow: bool) -> void:
	picker.pick(source, item, more_may_follow)
