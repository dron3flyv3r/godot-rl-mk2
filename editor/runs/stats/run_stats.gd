@tool
extends RefCounted
## Every stat tile of a live run: one of each global class that extends RLRunStat, by order(), then label(). A new tile
## is one class_name script. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")


static func create_all() -> Array[RLRunStat]:
	var stats: Array[RLRunStat] = []
	for script in GlobalClasses.extending(&"RLRunStat"):
		stats.append(script.new())
	stats.sort_custom(func(a: RLRunStat, b: RLRunStat) -> bool:
		return a.order() < b.order() or (a.order() == b.order() and a.label() < b.label()))
	return stats
