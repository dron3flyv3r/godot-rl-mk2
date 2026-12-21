@tool
extends RefCounted
## One row of a chart's hover tooltip: a series' colour, its label and its value at the pointer ("run_3", "1.44"), or a
## marker under the pointer (its colour and label, no value). Preloaded, no class_name.

var color := Color()
var label := ""
## Empty for a marker.
var value := ""


static func of(color_: Color, label_: String, value_ := "") -> RefCounted:
	var row: RefCounted = load("res://addons/godot_rl/editor/ui/chart/chart_hover_row.gd").new()
	row.color = color_
	row.label = label_
	row.value = value_
	return row
