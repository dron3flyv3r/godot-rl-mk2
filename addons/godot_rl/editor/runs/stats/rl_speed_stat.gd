@tool
class_name RLSpeedStat
extends RLRunStat
## How fast the run trains at its last update: "8.5k steps/s"; "Paused" while the game is paused.

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")


func label() -> String:
	return "Speed"


func value_text(entry: RLRunEntry) -> String:
	if entry.is_paused():
		return ActiveWords.PAUSED
	return LiveText.speed(entry.progress())


func width_chars() -> int:
	return 14


func order() -> int:
	return 20
