@tool
extends RefCounted
## Saves a behavior's file. It is a step of the editor's undo history, run after a change of the behavior and after the
## change is undone or redone, so the file on disk always says what the behavior says. Preloaded, no class_name.

var behavior: RLBehavior
## The result of the last save.
var error := OK


func _init(behavior_: RLBehavior) -> void:
	behavior = behavior_


func save() -> void:
	error = ResourceSaver.save(behavior)
