@tool
extends VBoxContainer
## The view of one place in a result tree. A kind's view is the script views/<kind>_view.gd that extends this; ResultViews
## finds it by that name. _show_tree() is called for the first tree and for every later one of the same kind, so a view
## changes its controls and keeps what the user did (a zoom, a sorting, a place scrolled to). Preloaded, no class_name.

const RLResultSource := preload("res://addons/godot_rl/editor/tools/results/result_source.gd")
const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

const NARROWEST_EM := 16.0

## The kind of the tree the view was made for.
var kind := ""
## Set before the first show_result().
var source: RLResultSource
## The tree shown now.
var tree := {}


## The same Dictionary again changes nothing.
func show_result(next: Dictionary) -> void:
	if not is_same(tree, next):
		tree = next
		_show_tree()


## Shows `tree`.
func _show_tree() -> void:
	pass


## The data as CSV; empty for a view without data.
func csv() -> String:
	return ""


## The line charts in the view share the settings of `sync` from now on.
func follow(_sync: RLChartSync) -> void:
	pass


## Shows what `other`, a view of the same tree, shows after what the user did to it.
func look_like(_other: VBoxContainer) -> void:
	pass


## In a row, the width in font sizes below which it goes under the others.
func narrowest_em() -> float:
	return NARROWEST_EM


## Whether the view takes the height that is left on the page, or only what it needs.
func fill_height(fills: bool) -> void:
	size_flags_vertical = Control.SIZE_EXPAND_FILL if fills else Control.SIZE_FILL


func fills_height() -> bool:
	return size_flags_vertical & Control.SIZE_EXPAND != 0
