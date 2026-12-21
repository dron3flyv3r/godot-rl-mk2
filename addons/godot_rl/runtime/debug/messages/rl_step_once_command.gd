@tool
class_name RLStepOnceCommand
extends RLDebugCommand
## Runs one physics tick of a paused game, then pauses it again.


func id() -> StringName:
	return &"step_once"


func apply(link: RLGameLink) -> void:
	link.step_once()
