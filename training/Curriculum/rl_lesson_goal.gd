@tool
class_name RLLessonGoal
extends Resource
## When a lesson is complete. Checked after every update once the minimum steps passed and the lesson's
## ramps reached their end. Only episodes drawn from the lesson's final values count (no revisits), and
## the window starts empty in every lesson and must be full before the goal can pass.

## Mirrors GodotRL.Curriculum.GoalMeasure.
enum Measure {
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

## Mirrors GodotRL.Curriculum.GoalCompare.
enum Compare { AT_LEAST, AT_MOST }

@export var measure := Measure.SUCCESS_RATE
@export var threshold := 0.8
@export var compare := Compare.AT_LEAST
## Episodes (or updates, for a metric) the goal averages over.
@export_range(1, 10000, 1, "or_greater") var window := 100
## Steps the lesson lasts at least.
@export_range(0, 1000000000, 1, "or_greater") var min_steps := 0
## The metric a METRIC goal reads, by its full name ("game/<name>"); set it from code with for_metric().
@export var metric: StringName


## A goal on a game metric: the mean of `metric` over the last `window_` updates against `threshold_`.
static func for_metric(metric_: RLMetric, threshold_: float, compare_ := Compare.AT_LEAST, window_ := 10) -> RLLessonGoal:
	var goal := RLLessonGoal.new()
	goal.measure = Measure.METRIC
	goal.metric = metric_.name
	goal.threshold = threshold_
	goal.compare = compare_
	goal.window = window_
	return goal


## A goal on episodes: `measure_` over the last `window_` episodes against `threshold_`.
static func of(measure_: Measure, threshold_: float, compare_ := Compare.AT_LEAST, window_ := 100) -> RLLessonGoal:
	var goal := RLLessonGoal.new()
	goal.measure = measure_
	goal.threshold = threshold_
	goal.compare = compare_
	goal.window = window_
	return goal
