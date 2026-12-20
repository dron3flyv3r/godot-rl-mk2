@tool
class_name RLTimeLeftStat
extends RLRunStat
## What is left of the budget at the speed of the last update: "5 m 38 s"; "Paused" while the game is paused, unknown
## once the run stopped training.

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")


func label() -> String:
	return "Time left"


func value_text(live: LiveRun) -> String:
	if not live.is_active():
		return LiveText.UNKNOWN
	if live.paused:
		return ActiveWords.PAUSED
	return LiveText.time_left(live.progress())


func width_chars() -> int:
	return 10


func order() -> int:
	return 40
