@tool
class_name RLStopCommand
extends RLDebugCommand
## Ends training: every session writes its model and a checkpoint, and a launched game quits.


func id() -> StringName:
	return &"stop"


func apply(link: RLGameLink) -> void:
	link.stop()
