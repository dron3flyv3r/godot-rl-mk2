@tool
class_name RLTimeScaleCommand
extends RLDebugCommand
## Sets how many times faster physics runs.

var scale := 1.0


func id() -> StringName:
	return &"time_scale"


func apply(link: RLGameLink) -> void:
	link.set_time_scale(scale)
