@tool
extends RefCounted
## How the editor words a training session's numbers ("41 %", "4.2k steps/s", "1 m 35 s left", "lesson 2/4"), and the
## one line that summarises the run for the top of the GodotRL screen. Preloaded, no class_name.

const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")

const UNKNOWN := "-"
const SEPARATOR := " · "
const OTHERS_FORMAT := "%s +%d"
const PERCENT := "%d %%"
## The widest percent: what a label of fixed width is measured with.
const WIDEST_PERCENT := "100 %"


## "61,500 / 150,000", or just the steps without a budget.
static func steps(progress: RLRunProgress) -> String:
	if progress.budget == null:
		return RunText.count(progress.steps)
	return "%s / %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))]


## "41 %" (a run past its budget says "100 %"); unknown without a budget.
static func percent(progress: RLRunProgress) -> String:
	var done: Variant = progress.fraction_done()
	return PERCENT % roundi(clampf(float(done), 0.0, 1.0) * 100.0) if done != null else UNKNOWN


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


## A metric's value in its own format: a share as "62%", a count whole, a duration in minutes and seconds.
static func metric_value(value: float, format: RLMetric.RLMetricFormat) -> String:
	match format:
		RLMetric.RLMetricFormat.PERCENT:
			return "%d%%" % roundi(value * 100.0)
		RLMetric.RLMetricFormat.COUNT:
			return RunText.count(roundi(value))
		RLMetric.RLMetricFormat.DURATION:
			return RunText.duration(value)
	return ChartMath.value_label(value)


static func reward(value: Variant) -> String:
	return ChartMath.value_label(float(value)) if value != null else UNKNOWN


## The summary line of a training run: "reach_discrete training · lesson 2/4 · 41 % · 4.2k steps/s" ("reach_discrete
## paused · lesson 2/4 · 41 %": a paused run has no speed). Empty when no session trains (nothing is reported, or every
## session ended).
static func summary(status: RLAcademyStatus, paused: bool) -> String:
	var active: Array[RLSessionStatus] = []
	for session in status.sessions:
		if session.is_active():
			active.append(session)
	if active.is_empty():
		return ""
	var first: RLSessionStatus = active[0]
	var name := first.behavior if active.size() == 1 else OTHERS_FORMAT % [first.behavior, active.size() - 1]
	var parts := PackedStringArray(["%s %s" % [name, ActiveWords.of(paused).to_lower()]])
	var progress: RLRunProgress = first.section(RLRunProgress)
	var workers := WorkerWords.count_text(first.section(RLRunWorkers))
	for part in [lesson(progress), percent(progress), "" if paused else speed(progress), workers]:
		if part != "" and part != UNKNOWN:
			parts.append(part)
	return SEPARATOR.join(parts)
