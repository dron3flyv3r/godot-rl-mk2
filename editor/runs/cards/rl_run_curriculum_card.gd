@tool
class_name RLRunCurriculumCard
extends RLRunGridCard
## The curriculum: which lesson the run is in, its steps in that lesson, what the lesson's goal measures against its
## threshold and how far the goal's window is filled. Shown for a run with lessons only.

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

enum Row { LESSON, IN_LESSON, GOAL, NOW, WINDOW }

const CAPTIONS := {
	Row.LESSON: "Lesson",
	Row.IN_LESSON: "In this lesson",
	Row.GOAL: "Goal",
	Row.NOW: "Now",
	Row.WINDOW: "Window",
}
const ORDER: Array[Row] = [Row.LESSON, Row.IN_LESSON, Row.GOAL, Row.NOW, Row.WINDOW]
const COMPARE_SIGNS := {RLRunCurriculum.Compare.AT_LEAST: "≥", RLRunCurriculum.Compare.AT_MOST: "≤"}
const MET_TEXT := " (met)"


func title() -> String:
	return "Curriculum"


func order() -> int:
	return 40


func follows_live_run() -> bool:
	return true


func is_relevant(entry: RunEntry) -> bool:
	var progress: RLRunProgress = EntryReading.section(entry, RLRunProgress)
	return progress.lessons > 0 and progress.lesson != null


func fill(entry: RunEntry) -> void:
	var progress: RLRunProgress = EntryReading.section(entry, RLRunProgress)
	var curriculum: RLRunCurriculum = EntryReading.section(entry, RLRunCurriculum)
	_show_row(Row.LESSON, "%d of %d" % [int(progress.lesson) + 1, progress.lessons])
	_show_row(Row.IN_LESSON, "%s steps" % RunText.count(curriculum.steps_in_lesson) if curriculum.steps_in_lesson > 0 else "")
	var has_goal := curriculum.has_goal()
	_show_row(Row.GOAL, _goal_text(curriculum) if has_goal else "")
	_show_row(Row.NOW, _now_text(curriculum) if has_goal else "")
	_show_row(Row.WINDOW, "%d of %d" % [curriculum.window_count, curriculum.window_size] if has_goal and curriculum.window_size > 0 else "")
	grid.arrange(ORDER, CAPTIONS)


func _show_row(row: Row, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


static func _goal_text(curriculum: RLRunCurriculum) -> String:
	return "%s %s %s" % [curriculum.goal.to_lower(), COMPARE_SIGNS[curriculum.compare],
			LiveText.metric_value(float(curriculum.threshold), curriculum.format)]


static func _now_text(curriculum: RLRunCurriculum) -> String:
	var now := LiveText.UNKNOWN if curriculum.value == null else LiveText.metric_value(float(curriculum.value), curriculum.format)
	return now + (MET_TEXT if curriculum.met else "")
