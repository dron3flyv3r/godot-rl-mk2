@tool
class_name RLStepsStat
extends RLRunStat
## The steps trained and the budget: "122,881 / 3,000,000" (the steps alone without a budget).

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")


func label() -> String:
	return "Steps"


func value_text(entry: RLRunEntry) -> String:
	return LiveText.steps(entry.progress())


func width_chars() -> int:
	return 22


func order() -> int:
	return 10
