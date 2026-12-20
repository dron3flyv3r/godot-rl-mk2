@tool
class_name RLRunResultsCard
extends RLRunGridCard
## What a run reached: its steps of the budget, how long it took, its episodes, its final and best reward, its lesson
## and how it ended. A training run's numbers are its game's latest report and move with it.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")

enum Row { STEPS, DURATION, EPISODES, FINAL_REWARD, BEST_REWARD, LESSON, ENDED }

const CAPTIONS := {
	Row.STEPS: "Steps",
	Row.DURATION: "Duration",
	Row.EPISODES: "Episodes",
	Row.FINAL_REWARD: "Final reward",
	Row.BEST_REWARD: "Best reward",
	Row.LESSON: "Lesson",
	Row.ENDED: "Ended",
}
const ORDER: Array[Row] = [Row.STEPS, Row.DURATION, Row.EPISODES, Row.FINAL_REWARD, Row.BEST_REWARD, Row.LESSON, Row.ENDED]
const UNKNOWN := "-"
const SO_FAR := " (so far)"
const SEPARATOR := " · "


func title() -> String:
	return "Results"


func order() -> int:
	return 10


func follows_live_run() -> bool:
	return true


func fill(entry: RunEntry) -> void:
	var progress: RLRunProgress = EntryReading.section(entry, RLRunProgress)
	var training := EntryReading.is_training(entry)
	_show_row(Row.STEPS, RunText.count(progress.steps) if progress.budget == null
			else "%s of %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))])
	_show_row(Row.DURATION, RunText.duration(progress.elapsed_seconds))
	_show_row(Row.EPISODES, RunText.count(progress.episodes))
	_show_row(Row.FINAL_REWARD, reward_text(progress.reward) + (SO_FAR if training and progress.reward != null else ""))
	_show_row(Row.BEST_REWARD, _best_text(entry, progress))
	_show_row(Row.LESSON, _lesson_text(progress, training))
	_show_row(Row.ENDED, "" if training else _ended_text(entry.run))
	grid.arrange(ORDER, CAPTIONS)


static func reward_text(reward: Variant) -> String:
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN


func _show_row(row: Row, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


static func _best_text(entry: RunEntry, progress: RLRunProgress) -> String:
	var best := reward_text(progress.best_reward)
	if progress.best_reward == null:
		return best
	if progress.best_step != null:
		best += " at %s" % ChartMath.steps_label(float(progress.best_step))
	if FileAccess.file_exists(entry.run.of(RunFolder.BEST)):
		best += " (kept as %s)" % RunFolder.BEST
	return best


static func _lesson_text(progress: RLRunProgress, training: bool) -> String:
	if progress.lessons <= 0 or progress.lesson == null:
		return ""
	var last := int(progress.lesson) + 1 == progress.lessons
	return "%d of %d%s" % [int(progress.lesson) + 1, progress.lessons, " (final)" if last and not training else ""]


static func _ended_text(run: RunFolder) -> String:
	var word := FinishWords.of_run(run)
	return word + SEPARATOR + run.finished_detail if not run.finished_detail.is_empty() else word
