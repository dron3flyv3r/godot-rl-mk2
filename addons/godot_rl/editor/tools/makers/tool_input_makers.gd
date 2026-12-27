@tool
extends RefCounted
## The makers of tool inputs (RLToolInputMaker), found among the project's global classes. Of two for one input kind the first by path
## counts. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

var _by_kind: Dictionary[StringName, RLToolInputMaker] = {}


func _init() -> void:
	refresh()


## Looks for makers again: one may have been written since.
func refresh() -> void:
	_by_kind.clear()
	for script in GlobalClasses.of_kind(RLToolInputMaker):
		var maker: RLToolInputMaker = script.new()
		_by_kind.get_or_add(maker.input_kind(), maker)


## Null when nothing makes inputs of this kind.
func of(kind: StringName) -> RLToolInputMaker:
	return _by_kind.get(kind)
