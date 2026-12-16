@tool
class_name RLPauseOnRewardCommand
extends RLDebugCommand
## Pauses the game after any step in which one of `sources` (reward source names, RLRewardSource.name) gives the
## inspected agent a reward; empty: never. Arming only the sources worth stopping at (a hit wall, not the shaping paid
## every step) keeps the game running between them.

var sources := PackedStringArray()


func id() -> StringName:
	return &"pause_on_reward"


func apply(link: RLGameLink) -> void:
	link.pause_sources = sources.duplicate()
