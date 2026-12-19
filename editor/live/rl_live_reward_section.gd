@tool
class_name RLLiveRewardSection
extends RLLiveSection
## The run's reward: the recent episodes' mean (of the current lesson), the last evaluation's mean once the run evaluated
## (the reading a goal checks then), the best the run has kept so far and how many episodes it played.

const LiveText := preload("res://addons/godot_rl/editor/live/live_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

const MEAN := "Mean reward"
const EVALUATION := "Evaluation reward"
const BEST := "Best reward"
const EPISODES := "Episodes"

var grid: ValueGrid


func title() -> String:
	return "Reward"


func order() -> int:
	return 10


func build(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func show_run(run: LiveRun) -> void:
	var progress := run.progress()
	grid.set_value(MEAN, LiveText.reward(progress.reward), "Mean reward of the current lesson's recent episodes")
	if progress.evaluation_reward != null or grid.has_row(EVALUATION):
		grid.set_value(EVALUATION, LiveText.reward(progress.evaluation_reward),
				"Mean reward of the last evaluation (RLEvaluation): what the best model and a reward goal read")
	grid.set_value(BEST, LiveText.best_reward(progress), "The best reward so far and the step it was reached at")
	grid.set_value(EPISODES, RunText.count(progress.episodes))
