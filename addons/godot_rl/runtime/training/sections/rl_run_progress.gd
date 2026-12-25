@tool
class_name RLRunProgress
extends RLRunSection
## How far a run got (run.json and status section "progress"): steps and budget, updates, episodes, wall time, speed,
## the recent mean reward, the last evaluation's mean reward, the kept best reward and the step it was reached at, and the curriculum lesson. A value
## not known yet is null: budget without total steps, speed before the first update, rewards before the first
## episode, the evaluation reward before an evaluation ended, lesson without a curriculum.


class RLKeys:
	const SECTION := "progress"
	const STEPS := "steps"
	const BUDGET := "budget"
	const UPDATES := "updates"
	const EPISODES := "episodes"
	const ELAPSED_SECONDS := "elapsed_seconds"
	const CHECKPOINT_SECONDS := "checkpoint_seconds"
	const STEPS_PER_SECOND := "steps_per_second"
	const REWARD := "reward"
	const EVALUATION_REWARD := "evaluation_reward"
	const BEST_REWARD := "best_reward"
	const BEST_STEP := "best_step"
	const LESSON := "lesson"
	const LESSONS := "lessons"


var steps := 0
var budget: Variant = null
var updates := 0
var episodes := 0
var elapsed_seconds := 0.0
## How long the run had trained when its newest checkpoint was saved; null before one, and in runs of older versions.
var checkpoint_seconds: Variant = null
var steps_per_second: Variant = null
## Mean reward of the current lesson's recent episodes.
var reward: Variant = null
## Mean reward of the last evaluation (RLEvaluation): the reading a goal checks when the run evaluates.
var evaluation_reward: Variant = null
var best_reward: Variant = null
## The step the best reward was reached at; null before one.
var best_step: Variant = null
## The current lesson's index (0 first); null without a curriculum.
var lesson: Variant = null
var lessons := 0


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	steps = int(data.get(RLKeys.STEPS, 0))
	budget = whole_or_null(data.get(RLKeys.BUDGET))
	updates = int(data.get(RLKeys.UPDATES, 0))
	episodes = int(data.get(RLKeys.EPISODES, 0))
	elapsed_seconds = float(data.get(RLKeys.ELAPSED_SECONDS, 0.0))
	checkpoint_seconds = number_or_null(data.get(RLKeys.CHECKPOINT_SECONDS))
	steps_per_second = number_or_null(data.get(RLKeys.STEPS_PER_SECOND))
	reward = number_or_null(data.get(RLKeys.REWARD))
	evaluation_reward = number_or_null(data.get(RLKeys.EVALUATION_REWARD))
	best_reward = number_or_null(data.get(RLKeys.BEST_REWARD))
	best_step = whole_or_null(data.get(RLKeys.BEST_STEP))
	lesson = whole_or_null(data.get(RLKeys.LESSON))
	lessons = int(data.get(RLKeys.LESSONS, 0))


## Steps done as a share of the budget (0..1), or null without a budget.
func fraction_done() -> Variant:
	if budget == null or int(budget) <= 0:
		return null
	return clampf(float(steps) / float(budget), 0.0, 1.0)
