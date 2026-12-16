@tool
class_name RLEndEpisodeCommand
extends RLDebugCommand
## Ends the episode of an agent at its next step (interrupted, not failed).

var path := NodePath()


func id() -> StringName:
	return &"end_episode"


func apply(link: RLGameLink) -> void:
	link.end_episode(path)
