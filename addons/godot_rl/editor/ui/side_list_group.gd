@tool
extends RefCounted
## A group of a SideList: a header (a title and a dim hint, "train.tscn" and "reach_target_3d") over its rows. The filter
## keeps a group's every row when the group's title or hint matches. Preloaded, no class_name.

const RLSideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")

var title := ""
var hint := ""
var rows: Array[RLSideListRow] = []


func _init(title_ := "", hint_ := "") -> void:
	title = title_
	hint = hint_


## Whether the filter text `needle` (lower case, not empty) is in the title or the hint.
func matches(needle: String) -> bool:
	return title.to_lower().contains(needle) or hint.to_lower().contains(needle)
