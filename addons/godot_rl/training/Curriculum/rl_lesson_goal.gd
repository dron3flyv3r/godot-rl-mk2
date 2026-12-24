@tool
class_name RLLessonGoal
extends Resource
## When a lesson is learned: a measure, the value it has to reach, and how many episodes it is averaged over.
## It is checked after every update, once Min Steps have passed and the lesson's ramps reached their end.
## Only episodes played with the lesson's final values count (no revisits), and the window starts empty in
## every lesson and must be full.
##
## An episode goal keeps one window for each behavior, and every window has to pass.

## What a goal measures.
##
## Mirrors GodotRL.Curriculum.GoalMeasure.
enum RLMeasure {
	## Share of the window's episodes that ended with RL.EpisodeResult.SUCCESS.
	SUCCESS_RATE,
	## Mean episode reward over the window.
	REWARD,
	## Mean episode length over the window.
	EPISODE_LENGTH,
	## Steps in the lesson (a schedule: no window).
	STEPS,
	## Mean of a game metric over the last `window` updates that recorded it.
	METRIC,
}

## Which side of the threshold passes: AT_LEAST or AT_MOST.
##
## Mirrors GodotRL.Curriculum.GoalCompare.
enum RLCompare { AT_LEAST, AT_MOST }

## What is measured.
@export var measure := RLMeasure.SUCCESS_RATE
## The value the measure has to reach. A success rate goes from 0 to 1.
@export var threshold := 0.8
## Whether the measure has to be at least or at most the threshold.
@export var compare := RLCompare.AT_LEAST
## How many episodes the goal averages over (updates, for a metric). Not used by a STEPS goal.
@export_range(1, 10000, 1, "or_greater") var window := 100
## The fewest training steps the lesson lasts.
@export_range(0, 1000000000, 1, "or_greater") var min_steps := 0
## The metric a METRIC goal reads, by its full name (`game/<name>`). Pick it in the Inspector, or make the
## goal with for_metric().
@export var metric: StringName


## A goal on a number your game records: the mean of `metric` over the last `window` updates.
static func for_metric(metric_: RLMetric, threshold_: float, compare_ := RLCompare.AT_LEAST, window_ := 10) -> RLLessonGoal:
	var goal := RLLessonGoal.new()
	goal.measure = RLMeasure.METRIC
	goal.metric = metric_.name
	goal.threshold = threshold_
	goal.compare = compare_
	goal.window = window_
	return goal


## A goal on episodes: `measure` over the last `window` episodes.
static func of(measure_: RLMeasure, threshold_: float, compare_ := RLCompare.AT_LEAST, window_ := 100) -> RLLessonGoal:
	var goal := RLLessonGoal.new()
	goal.measure = measure_
	goal.threshold = threshold_
	goal.compare = compare_
	goal.window = window_
	return goal
