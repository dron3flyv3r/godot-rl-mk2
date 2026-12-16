@tool
class_name RLRunResultsGroup
extends RLRunDetailGroup
## What a run reached: its steps of the budget, how long it took, its final and best reward, its episodes and lesson.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

const UNKNOWN := "-"


func title() -> String:
	return "Results"


func order() -> int:
	return 0


func fill(_context: RLEditorContext, entry: RunEntry) -> void:
	var progress := entry.progress()
	var live := entry.is_live()
	grid.set_value("Steps", RunText.count(progress.steps) if progress.budget == null
			else "%s / %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))])
	grid.set_value("Duration", RunText.duration(progress.elapsed_seconds))
	var reward := _reward_text(progress.reward)
	grid.set_value("Final reward", reward + (" (so far)" if live and progress.reward != null else ""))
	var best := _reward_text(progress.best_reward)
	if progress.best_reward != null:
		if progress.best_step != null:
			best += " at %s" % ChartMath.steps_label(float(progress.best_step))
		if FileAccess.file_exists(entry.run.of(RunFolder.BEST)):
			best += " (kept)"
	grid.set_value("Best reward", best)
	grid.set_value("Episodes", RunText.count(progress.episodes))
	if progress.lessons > 0 and progress.lesson != null:
		var last := int(progress.lesson) + 1 == progress.lessons
		grid.set_value("Lesson", "%d of %d%s" % [int(progress.lesson) + 1, progress.lessons, " (final)" if last and not live else ""])
	else:
		grid.remove_row("Lesson")


static func _reward_text(reward: Variant) -> String:
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN
