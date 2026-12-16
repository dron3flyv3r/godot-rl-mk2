@tool
extends RefCounted
## A vertical line across a chart at one moment (a lesson change): where it is on each axis and its label
## ("lesson 2"). Preloaded, no class_name.

var step := 0
var time := 0.0
var label := ""


static func at(step_: int, time_: float, label_: String) -> RefCounted:
	var marker: RefCounted = load("res://addons/godot_rl/editor/ui/chart/chart_marker.gd").new()
	marker.step = step_
	marker.time = time_
	marker.label = label_
	return marker
