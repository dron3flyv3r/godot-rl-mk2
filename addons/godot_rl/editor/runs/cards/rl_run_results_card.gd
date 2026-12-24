@tool
class_name RLRunResultsCard
extends RLRunGridCard
## What a run reached: its steps of the budget, how long it took, its episodes, its final and best reward, its lesson
## and how it ended. A training run's numbers are its game's latest report and move with it.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

enum RLRow { STEPS, DURATION, EPISODES, FINAL_REWARD, BEST_REWARD, LESSON, ENDED }

const CAPTIONS := {
	RLRow.STEPS: "Steps",
	RLRow.DURATION: "Duration",
	RLRow.EPISODES: "Episodes",
	RLRow.FINAL_REWARD: "Final reward",
	RLRow.BEST_REWARD: "Best reward",
	RLRow.LESSON: "Lesson",
	RLRow.ENDED: "Ended",
}
const ORDER: Array[RLRow] = [RLRow.STEPS, RLRow.DURATION, RLRow.EPISODES, RLRow.FINAL_REWARD, RLRow.BEST_REWARD, RLRow.LESSON, RLRow.ENDED]
const UNKNOWN := "-"
const SO_FAR := " (so far)"
const SEPARATOR := " · "


func title() -> String:
	return "Results"


func order() -> int:
	return 10


func show(entry: RLRunEntry) -> void:
	var progress: RLRunProgress = entry.section(RLRunProgress)
	var training := entry.is_live()
	_show_row(RLRow.STEPS, RunText.count(progress.steps) if progress.budget == null
			else "%s of %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))])
	_show_row(RLRow.DURATION, RunText.duration(progress.elapsed_seconds))
	_show_row(RLRow.EPISODES, RunText.count(progress.episodes))
	_show_row(RLRow.FINAL_REWARD, reward_text(progress.reward) + (SO_FAR if training and progress.reward != null else ""))
	_show_row(RLRow.BEST_REWARD, _best_text(entry, progress))
	_show_row(RLRow.LESSON, _lesson_text(progress, training))
	_show_row(RLRow.ENDED, "" if training else _ended_text(entry))
	grid.arrange(ORDER, CAPTIONS)


static func reward_text(reward: Variant) -> String:
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN


func _show_row(row: RLRow, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


static func _best_text(entry: RLRunEntry, progress: RLRunProgress) -> String:
	var best := reward_text(progress.best_reward)
	if progress.best_reward == null:
		return best
	if progress.best_step != null:
		best += " at %s" % ChartMath.steps_label(float(progress.best_step))
	if FileAccess.file_exists(entry.run.of(RLRunFolder.BEST)):
		best += " (kept as %s)" % RLRunFolder.BEST
	return best


static func _lesson_text(progress: RLRunProgress, training: bool) -> String:
	if progress.lessons <= 0 or progress.lesson == null:
		return ""
	var last := int(progress.lesson) + 1 == progress.lessons
	return "%d of %d%s" % [int(progress.lesson) + 1, progress.lessons, " (final)" if last and not training else ""]


static func _ended_text(entry: RLRunEntry) -> String:
	var word := entry.state_word()
	var detail := entry.run.finished_detail
	return word + SEPARATOR + detail if not detail.is_empty() else word
