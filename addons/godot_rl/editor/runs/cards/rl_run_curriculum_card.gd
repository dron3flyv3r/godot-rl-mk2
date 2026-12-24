@tool
class_name RLRunCurriculumCard
extends RLRunGridCard
## The curriculum: which lesson the run is in, its steps in that lesson, what the lesson's goal measures against its
## threshold and how far the goal's window is filled. Shown for a run with lessons only.

const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

enum RLRow { LESSON, IN_LESSON, GOAL, NOW, WINDOW }

const CAPTIONS := {
	RLRow.LESSON: "Lesson",
	RLRow.IN_LESSON: "In this lesson",
	RLRow.GOAL: "Goal",
	RLRow.NOW: "Now",
	RLRow.WINDOW: "Window",
}
const ORDER: Array[RLRow] = [RLRow.LESSON, RLRow.IN_LESSON, RLRow.GOAL, RLRow.NOW, RLRow.WINDOW]
const COMPARE_SIGNS := {RLRunCurriculum.RLCompare.AT_LEAST: "≥", RLRunCurriculum.RLCompare.AT_MOST: "≤"}
const MET_TEXT := " (met)"


func title() -> String:
	return "Curriculum"


func order() -> int:
	return 40


func is_relevant(entry: RLRunEntry) -> bool:
	var progress: RLRunProgress = entry.section(RLRunProgress)
	return progress.lessons > 0 and progress.lesson != null


func show(entry: RLRunEntry) -> void:
	var progress: RLRunProgress = entry.section(RLRunProgress)
	var curriculum: RLRunCurriculum = entry.section(RLRunCurriculum)
	_show_row(RLRow.LESSON, "%d of %d" % [int(progress.lesson) + 1, progress.lessons])
	_show_row(RLRow.IN_LESSON, "%s steps" % RunText.count(curriculum.steps_in_lesson) if curriculum.steps_in_lesson > 0 else "")
	var has_goal := curriculum.has_goal()
	_show_row(RLRow.GOAL, _goal_text(curriculum) if has_goal else "")
	_show_row(RLRow.NOW, _now_text(curriculum) if has_goal else "")
	_show_row(RLRow.WINDOW, "%d of %d" % [curriculum.window_count, curriculum.window_size] if has_goal and curriculum.window_size > 0 else "")
	grid.arrange(ORDER, CAPTIONS)


func _show_row(row: RLRow, value: String) -> void:
	set_or_remove(CAPTIONS[row], value)


static func _goal_text(curriculum: RLRunCurriculum) -> String:
	return "%s %s %s" % [curriculum.goal.to_lower(), COMPARE_SIGNS[curriculum.compare],
			LiveText.metric_value(float(curriculum.threshold), curriculum.format)]


static func _now_text(curriculum: RLRunCurriculum) -> String:
	var now := LiveText.UNKNOWN if curriculum.value == null else LiveText.metric_value(float(curriculum.value), curriculum.format)
	return now + (MET_TEXT if curriculum.met else "")
