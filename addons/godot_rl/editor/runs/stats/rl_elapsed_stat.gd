@tool
class_name RLElapsedStat
extends RLRunStat
## How long the run has trained: "1 m 35 s".

const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")


func label() -> String:
	return "Elapsed"


func value_text(entry: RLRunEntry) -> String:
	return RunText.duration(entry.progress().elapsed_seconds)


func width_chars() -> int:
	return 10


func order() -> int:
	return 30
