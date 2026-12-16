@tool
class_name RLPauseOnRewardCommand
extends RLDebugCommand
## Pauses the game after any step that gives the inspected agent a reward.

var enabled := true


func id() -> StringName:
	return &"pause_on_reward"


func apply(link: RLGameLink) -> void:
	link.pause_on_reward = enabled
