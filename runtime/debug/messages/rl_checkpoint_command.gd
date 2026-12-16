@tool
class_name RLCheckpointCommand
extends RLDebugCommand
## Every running session writes a checkpoint after its next update.


func id() -> StringName:
	return &"checkpoint"


func apply(link: RLGameLink) -> void:
	link.request_checkpoint()
