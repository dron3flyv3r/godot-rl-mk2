@tool
# docs: internal
class_name RLPlayMode
extends RLLaunchMode
## Plays the scene without training: the agents play their behaviors' own sources (a model or a heuristic).


func id() -> StringName:
	return &"play"


func label() -> String:
	return "Playing"


func builds_sessions() -> bool:
	return false


func needs_academy() -> bool:
	return false
