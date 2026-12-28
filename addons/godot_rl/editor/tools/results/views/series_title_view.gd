@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## The name of a compared thing beside its colour.

const SeriesTitleResult := preload("res://addons/godot_rl/editor/tools/results/series_title_result.gd")
const RLColorKey := preload("res://addons/godot_rl/editor/ui/color_key.gd")

var key := RLColorKey.new()


func _init() -> void:
	key.is_bold = true
	add_child(key)


func _show_tree() -> void:
	key.place = tree[SeriesTitleResult.RLKeys.PLACE]
	key.say(tree[SeriesTitleResult.RLKeys.NAME])


## Still easy to read when small.
func narrowest_em() -> float:
	return NARROWEST_EM * 0.5
