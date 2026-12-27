@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## A result made of others: its views are the children of `box`, one for each place in the tree. Preloaded, no class_name.

const RLResultViews := preload("res://addons/godot_rl/editor/tools/results/result_views.gd")

const BLANK_LINE := "\n\n"

var box: Container


func show_views(trees: Array) -> void:
	RLResultViews.show_in(box, trees, source)


func views() -> Array[RLResultViews.RLResultView]:
	return RLResultViews.views_in(box)


## The data of every part, a blank line between two.
func csv() -> String:
	var parts := PackedStringArray()
	for view in views():
		var part := view.csv()
		if not part.is_empty():
			parts.append(part)
	return BLANK_LINE.join(parts)


func narrowest_em() -> float:
	var widest := 0.0
	for view in views():
		widest = maxf(widest, view.narrowest_em())
	return widest if widest > 0.0 else super()


func follow(sync: RLChartSync) -> void:
	for view in views():
		view.follow(sync)


func look_like(other: VBoxContainer) -> void:
	var own := views()
	var others: Array[RLResultViews.RLResultView] = other.views()
	for i in mini(own.size(), others.size()):
		own[i].look_like(others[i])


## Whether one of the parts takes the height that is left.
func any_fills_height() -> bool:
	return views().any(func(view: RLResultViews.RLResultView) -> bool: return view.fills_height())
