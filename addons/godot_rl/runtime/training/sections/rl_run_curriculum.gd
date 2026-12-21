@tool
class_name RLRunCurriculum
extends RLRunSection
## Where the curriculum stands (run.json and status section "curriculum"): the steps the current lesson ran and whether
## its ramps reached their end, and, when the lesson has a goal, what the goal measures, the side of the threshold that
## passes, the measure's value now (null while its window holds no episodes), how full the window is and whether the goal
## is met. The lesson itself (its number and the count) is the progress section's. Without a goal every goal field is null.


class Keys:
	const SECTION := "curriculum"
	const STEPS_IN_LESSON := "steps_in_lesson"
	const RAMPS_DONE := "ramps_done"
	const GOAL := "goal"
	const COMPARE := "compare"
	const THRESHOLD := "threshold"
	const VALUE := "value"
	const FORMAT := "format"
	const WINDOW_COUNT := "window_count"
	const WINDOW_SIZE := "window_size"
	const MIN_STEPS := "min_steps"
	const MET := "met"


## Which side of the threshold passes. Mirrors GodotRL.Curriculum.GoalCompare.
enum Compare { AT_LEAST, AT_MOST }

var steps_in_lesson := 0
var ramps_done := false
## What the goal measures in words ("Success rate"); empty when the lesson has no goal.
var goal := ""
var compare := Compare.AT_LEAST
var threshold: Variant = null
var value: Variant = null
var format := RLMetric.MetricFormat.NUMBER
var window_count := 0
var window_size := 0
var min_steps := 0
var met := false


func key() -> StringName:
	return Keys.SECTION


func read(data: Dictionary) -> void:
	steps_in_lesson = int(data.get(Keys.STEPS_IN_LESSON, 0))
	ramps_done = bool(data.get(Keys.RAMPS_DONE, false))
	goal = text_of(data, Keys.GOAL)
	compare = Compare.get(text_of(data, Keys.COMPARE).to_upper(), Compare.AT_LEAST)
	threshold = number_or_null(data.get(Keys.THRESHOLD))
	value = number_or_null(data.get(Keys.VALUE))
	format = RLMetric.MetricFormat.get(text_of(data, Keys.FORMAT).to_upper(), RLMetric.MetricFormat.NUMBER)
	window_count = int(data.get(Keys.WINDOW_COUNT, 0))
	window_size = int(data.get(Keys.WINDOW_SIZE, 0))
	min_steps = int(data.get(Keys.MIN_STEPS, 0))
	met = bool(data.get(Keys.MET, false))


func has_goal() -> bool:
	return not goal.is_empty()
