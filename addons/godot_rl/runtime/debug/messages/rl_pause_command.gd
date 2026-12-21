@tool
class_name RLPauseCommand
extends RLDebugCommand
## Pauses or resumes the game.

var paused := true


func id() -> StringName:
	return &"pause"


func apply(link: RLGameLink) -> void:
	link.set_paused(paused)
