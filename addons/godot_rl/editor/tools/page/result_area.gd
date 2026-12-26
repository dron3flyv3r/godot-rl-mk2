@tool
extends VBoxContainer
## The place for one result: it draws the tree once, hands the picture the next one, and makes another picture only when the result is
## of another shape. Preloaded, no class_name.

const RLResultViews := preload("res://addons/godot_rl/editor/tools/results/result_views.gd")

## What is drawn; null without a result.
var picture: Control

var _of_action: bool
var _tree := {}


func _init(of_action := false) -> void:
	_of_action = of_action
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	visible = false


## Draws `tree` (empty: nothing), whose clicks go to `handle`.
func show_tree(tree: Dictionary, handle: RefCounted) -> void:
	if tree.is_empty():
		clear()
		return
	if is_same(tree, _tree):
		return
	_tree = tree
	if is_instance_valid(picture) and RLResultViews.update(picture, tree):
		return
	_free_picture()
	picture = RLResultViews.build(tree, handle, _of_action)
	picture.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	picture.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(picture)
	visible = true


## Frees the picture now, not at the end of the frame: it may hold C# controls, which must be gone before a build is loaded.
func clear() -> void:
	_free_picture()
	_tree = {}
	visible = false


func _free_picture() -> void:
	if is_instance_valid(picture):
		picture.free()
	picture = null
