@tool
class_name RLUpdatesStat
extends RLRunStat
## How many times the policy was updated: "1,204".

const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")


func label() -> String:
	return "Updates"


func value_text(entry: RLRunEntry) -> String:
	return RunText.count(entry.progress().updates)


func width_chars() -> int:
	return 10


func order() -> int:
	return 50
