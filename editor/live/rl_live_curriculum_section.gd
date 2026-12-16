@tool
class_name RLLiveCurriculumSection
extends RLLiveSection
## The curriculum: which lesson the run is in, what the lesson's goal measures against its threshold and how far the goal's
## window is filled. Shown for a run with lessons only.

const LiveText := preload("res://addons/godot_rl/editor/live/live_text.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")

const LESSON := "Lesson"
const GOAL := "Goal"
const NOW := "Now"
const WINDOW := "Window"
const IN_LESSON := "In this lesson"
const COMPARE_SIGNS := {RLRunCurriculum.Compare.AT_LEAST: "≥", RLRunCurriculum.Compare.AT_MOST: "≤"}
const MET_TEXT := " (met)"

var grid: ValueGrid


func title() -> String:
	return "Curriculum"


func order() -> int:
	return 5


func build(_context: RLEditorContext) -> Control:
	grid = ValueGrid.new()
	return grid


func is_relevant(run: LiveRun) -> bool:
	return run.progress().lessons > 0 and run.progress().lesson != null


func show_run(run: LiveRun) -> void:
	var progress := run.progress()
	var curriculum := run.curriculum()
	grid.set_value(LESSON, "%d of %d" % [int(progress.lesson) + 1, progress.lessons])
	grid.set_value(IN_LESSON, "%s steps" % RunText.count(curriculum.steps_in_lesson))
	_show_goal(curriculum)


func _show_goal(curriculum: RLRunCurriculum) -> void:
	if not curriculum.has_goal():
		for caption in [GOAL, NOW, WINDOW]:
			grid.remove_row(caption)
		return
	grid.set_value(GOAL, "%s %s %s" % [curriculum.goal.to_lower(), COMPARE_SIGNS[curriculum.compare],
			LiveText.metric_value(float(curriculum.threshold), curriculum.format)])
	var now := LiveText.UNKNOWN if curriculum.value == null else LiveText.metric_value(float(curriculum.value), curriculum.format)
	grid.set_value(NOW, now + (MET_TEXT if curriculum.met else ""))
	if curriculum.window_size > 0:
		grid.set_value(WINDOW, "%d of %d" % [curriculum.window_count, curriculum.window_size])
	else:
		grid.remove_row(WINDOW)
