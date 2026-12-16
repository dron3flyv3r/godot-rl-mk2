@tool
extends RefCounted
## How the Live page words a session's numbers and state ("41%", "4.2k steps/s", "1 m 35 s left", "lesson 2/4",
## "Training", "Paused"), and the one line that summarises the run for the top of the GodotRL screen. Preloaded, no
## class_name.

const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")
const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const AcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

## How a session looks on the page: its state's colour.
enum Tone { ACTIVE, PAUSED, DONE, FAILED }

const UNKNOWN := "-"
const SEPARATOR := " · "
const OTHERS_FORMAT := "%s +%d"

const FINISH_LABELS := {
	SessionStatus.FinishKind.COMPLETED: "Finished",
	SessionStatus.FinishKind.STOP_CONDITION: "Goal reached",
	SessionStatus.FinishKind.STOPPED_BY_USER: "Stopped",
	SessionStatus.FinishKind.FAILED: "Failed",
	SessionStatus.FinishKind.DIVERGED: "Diverged",
	SessionStatus.FinishKind.PREFLIGHT_FAILED: "Preflight failed",
}
const STATE_LABELS := {
	SessionStatus.SessionState.CREATED: "Starting",
	SessionStatus.SessionState.PREFLIGHT: "Checking",
	SessionStatus.SessionState.RUNNING: "Training",
	SessionStatus.SessionState.FINISHED: "Finished",
	SessionStatus.SessionState.FAILED: "Failed",
}
const FAILED_FINISHES: Array = [SessionStatus.FinishKind.FAILED, SessionStatus.FinishKind.DIVERGED,
		SessionStatus.FinishKind.PREFLIGHT_FAILED]


## "Training", "Paused", "Finished", "Stopped", "Failed": what the session is doing.
static func state_label(run: LiveRun) -> String:
	if run.paused and run.is_active():
		return "Paused"
	if run.session.finish != null and FINISH_LABELS.has(run.session.finish):
		return FINISH_LABELS[run.session.finish]
	return STATE_LABELS[run.session.state]


static func tone(run: LiveRun) -> Tone:
	if run.is_active():
		return Tone.PAUSED if run.paused else Tone.ACTIVE
	if run.session.state == SessionStatus.SessionState.FAILED or FAILED_FINISHES.has(run.session.finish):
		return Tone.FAILED
	return Tone.DONE


## "61,500 / 150,000", or just the steps without a budget.
static func steps(progress: RLRunProgress) -> String:
	if progress.budget == null:
		return RunText.count(progress.steps)
	return "%s / %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))]


## "41%"; unknown without a budget.
static func percent(progress: RLRunProgress) -> String:
	var done: Variant = progress.fraction_done()
	return "%d%%" % roundi(float(done) * 100.0) if done != null else UNKNOWN


## "4.2k steps/s"; unknown before the first update.
static func speed(progress: RLRunProgress) -> String:
	if progress.steps_per_second == null:
		return UNKNOWN
	return "%s steps/s" % ChartMath.steps_label(float(progress.steps_per_second))


## What is left of the budget at the speed of the last update ("1 m 35 s"); unknown without a budget or a speed.
static func time_left(progress: RLRunProgress) -> String:
	if progress.budget == null or progress.steps_per_second == null or float(progress.steps_per_second) <= 0.0:
		return UNKNOWN
	var remaining := maxi(int(progress.budget) - progress.steps, 0)
	return RunText.duration(float(remaining) / float(progress.steps_per_second))


## "lesson 2/4"; empty without a curriculum.
static func lesson(progress: RLRunProgress) -> String:
	if progress.lessons <= 0 or progress.lesson == null:
		return ""
	return "lesson %d/%d" % [int(progress.lesson) + 1, progress.lessons]


## "1.31 at 120k"; unknown before an episode ended.
static func best_reward(progress: RLRunProgress) -> String:
	if progress.best_reward == null:
		return UNKNOWN
	var text := ChartMath.value_label(float(progress.best_reward))
	if progress.best_step != null:
		text += " at %s" % ChartMath.steps_label(float(progress.best_step))
	return text


## A metric's value in its own format: a share as "62%", a count whole, a duration in minutes and seconds.
static func metric_value(value: float, format: RLMetric.MetricFormat) -> String:
	match format:
		RLMetric.MetricFormat.PERCENT:
			return "%d%%" % roundi(value * 100.0)
		RLMetric.MetricFormat.COUNT:
			return RunText.count(roundi(value))
		RLMetric.MetricFormat.DURATION:
			return RunText.duration(value)
	return ChartMath.value_label(value)


static func reward(value: Variant) -> String:
	return ChartMath.value_label(float(value)) if value != null else UNKNOWN


## The summary line of a training run: "reach_discrete training · lesson 2/4 · 41% · 4.2k steps/s". Empty when no session
## trains (nothing is reported, or every session ended).
static func summary(status: AcademyStatus, paused: bool) -> String:
	var active: Array[SessionStatus] = []
	for session in status.sessions:
		if session.is_active():
			active.append(session)
	if active.is_empty():
		return ""
	var first: SessionStatus = active[0]
	var name := first.behavior if active.size() == 1 else OTHERS_FORMAT % [first.behavior, active.size() - 1]
	var parts := PackedStringArray(["%s %s" % [name, "paused" if paused else "training"]])
	var progress: RLRunProgress = first.section(RLRunProgress)
	for part in [lesson(progress), percent(progress), speed(progress)]:
		if part != "" and part != UNKNOWN:
			parts.append(part)
	return SEPARATOR.join(parts)
