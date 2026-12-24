@tool
class_name RLEvaluationRewardStat
extends RLRunStat
## The mean reward of the last evaluation (RLEvaluation), the reading the best model and a reward goal check: "0.113".
## Shown once the run has evaluated.

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")


func label() -> String:
	return "Evaluation reward"


func value_text(entry: RLRunEntry) -> String:
	return LiveText.reward(entry.progress().evaluation_reward)


func width_chars() -> int:
	return 16


func is_relevant(entry: RLRunEntry) -> bool:
	return entry.progress().evaluation_reward != null


func order() -> int:
	return 60
