@tool
extends RefCounted
## A curriculum moved to another lesson: when (step and wall time), from which lesson and to which. Preloaded,
## no class_name.

var step := 0
var time := 0.0
var from_lesson := 0
var to_lesson := 0


func _init(step_: int, time_: float, from_: int, to_: int) -> void:
	step = step_
	time = time_
	from_lesson = from_
	to_lesson = to_
