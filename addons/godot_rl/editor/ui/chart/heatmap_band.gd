@tool
extends RefCounted
## A label under a run of a heatmap's columns. Preloaded, no class_name.

var label := ""
var first := 0
var count := 0


func _init(label_: String, first_: int, count_: int) -> void:
	label = label_
	first = first_
	count = count_
