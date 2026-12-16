@tool
extends RefCounted
## One behavior's training session as the Academy reports it (AcademyStatus.sessions). A value that is not known yet
## is null: budget without total steps, speed before the first update, rewards before the first episode, lesson
## without a curriculum, finish before the session ended. Read from the dictionary the C# engine writes (Keys); sent
## to the editor as it is. Preloaded, no class_name.

## Where a session is in its life.
enum SessionState { CREATED, PREFLIGHT, RUNNING, FINISHED, FAILED }

## How a session ended.
enum FinishKind { COMPLETED, STOP_CONDITION, STOPPED_BY_USER, FAILED, DIVERGED, PREFLIGHT_FAILED }


class Keys:
	const BEHAVIOR := &"behavior"
	const STATE := &"state"
	const STEPS := &"steps"
	const BUDGET := &"budget"
	const UPDATES := &"updates"
	const EPISODES := &"episodes"
	const ELAPSED_SECONDS := &"elapsed_seconds"
	const STEPS_PER_SECOND := &"steps_per_second"
	const REWARD := &"reward"
	const BEST_REWARD := &"best_reward"
	const BEST_STEP := &"best_step"
	const LESSON := &"lesson"
	const LESSONS := &"lessons"
	const FOLDER := &"folder"
	const FINISH := &"finish"
	const FINISH_DETAIL := &"finish_detail"
	const ALGORITHM := &"algorithm"
	const OBSERVATION_SIZE := &"observation_size"
	const ACTION_BRANCHES := &"action_branches"


var behavior := ""
var state: SessionState = SessionState.CREATED
var steps := 0
## Steps the session trains for, or null without a limit.
var budget: Variant = null
var updates := 0
var episodes := 0
var elapsed_seconds := 0.0
var steps_per_second: Variant = null
## Mean reward of the recent episodes.
var reward: Variant = null
var best_reward: Variant = null
var best_step := 0
var lesson: Variant = null
var lessons := 0
## The session's run folder; empty when nothing is written (a preflight).
var folder := ""
## A FinishKind once the session ended.
var finish: Variant = null
var finish_detail := ""
## The algorithm's label ("PPO").
var algorithm := ""
var observation_size := 0
var action_branches := 0


static func from_dict(data: Dictionary) -> RefCounted:
	var status: RefCounted = load("res://addons/godot_rl/runtime/training/session_status.gd").new()
	status.behavior = String(data.get(Keys.BEHAVIOR, ""))
	status.state = int(data.get(Keys.STATE, SessionState.CREATED))
	status.steps = int(data.get(Keys.STEPS, 0))
	status.budget = data.get(Keys.BUDGET)
	status.updates = int(data.get(Keys.UPDATES, 0))
	status.episodes = int(data.get(Keys.EPISODES, 0))
	status.elapsed_seconds = float(data.get(Keys.ELAPSED_SECONDS, 0.0))
	status.steps_per_second = data.get(Keys.STEPS_PER_SECOND)
	status.reward = data.get(Keys.REWARD)
	status.best_reward = data.get(Keys.BEST_REWARD)
	status.best_step = int(data.get(Keys.BEST_STEP, 0))
	status.lesson = data.get(Keys.LESSON)
	status.lessons = int(data.get(Keys.LESSONS, 0))
	status.folder = String(data.get(Keys.FOLDER, ""))
	status.finish = data.get(Keys.FINISH)
	status.finish_detail = String(data.get(Keys.FINISH_DETAIL, ""))
	status.algorithm = String(data.get(Keys.ALGORITHM, ""))
	status.observation_size = int(data.get(Keys.OBSERVATION_SIZE, 0))
	status.action_branches = int(data.get(Keys.ACTION_BRANCHES, 0))
	return status


func is_active() -> bool:
	return state == SessionState.PREFLIGHT or state == SessionState.RUNNING


## Steps done as a share of the budget (0..1), or null without a budget.
func fraction_done() -> Variant:
	if budget == null or int(budget) <= 0:
		return null
	return clampf(float(steps) / float(budget), 0.0, 1.0)
