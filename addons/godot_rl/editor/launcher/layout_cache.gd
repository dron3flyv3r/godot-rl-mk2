@tool
extends RefCounted
## What this machine has measured for a scene: the calibrated layout RLMultiProcess keeps in user://godot_rl/layouts.json
## (written by GodotRL.Distributed.Calibration.LayoutCache). The editor reads it only to word the Train menu and the Inspector
## ("6 × 16 · calibrated 14:02", "measured today, 4.1× one process"), so it matches an entry by what it can know before a
## run: the scene, the core count, the plugin version, the numbers held by hand and the parts of the update budget it can
## tell (Budget). The signature hash of the behaviors is left to the run, which measures again when it changed.
## Preloaded, no class_name.

const WorkerWords := preload("res://addons/godot_rl/editor/runs/live/worker_words.gd")
const PluginInfo := preload("res://addons/godot_rl/editor/common/plugin_info.gd")

## Where the file is. Mirrors GodotRL.Distributed.Calibration.LayoutCache.Format.
const PATH := "user://godot_rl/layouts.json"
## The file's version this reads.
const VERSION := 3


## The names in the file. Mirror GodotRL.Distributed.Calibration.LayoutCache.Keys.
class RLKeys:
	const VERSION := "version"
	const ENTRIES := "entries"
	const SCENE := "scene"
	const SIGNATURE := "signature"
	const CORES := "cores"
	const PLUGIN := "plugin"
	const WORKERS := "workers"
	const COPIES := "copies"
	const SPEEDUP := "speedup"
	const AGENTS_PER_COPY := "agents_per_copy"
	const CAPPED_AT := "capped_at"
	const UNCAPPED_SPEEDUP := "uncapped_speedup"
	const NEXT_WORKERS := "next_workers"
	const NEXT_COPIES := "next_copies"
	const ISOLATION := "isolation"
	const ISOLATION_REASON := "isolation_reason"
	const CALIBRATED_AT := "calibrated_at"
	const BUDGET := "budget"
	const STEPS_PER_UPDATE := "steps_per_update"
	const FLOOR := "floor"
	const ALLOW_LARGER := "allow_larger"
	const TRIALS := "trials"
	const STEPS_PER_SECOND := "steps_per_second"
	const FAILURE := "failure"
	const FIXED_WORKERS := "fixed_workers"
	const FIXED_COPIES := "fixed_copies"


## The update budget an entry must have been measured under, as far as the editor can tell: each part is null when it
## cannot (an Auto step floor is the algorithm's own number, known only once a run built its trainer).
class RLBudget:
	var steps_per_update: Variant = null
	var floor_per_agent: Variant = null
	var allow_larger: Variant = null


	## The parts named in `known` (under RLKeys.STEPS_PER_UPDATE, RLKeys.FLOOR, RLKeys.ALLOW_LARGER); a missing one stays unknown.
	static func of(known: Dictionary) -> RLBudget:
		var budget := RLBudget.new()
		budget.steps_per_update = known.get(RLKeys.STEPS_PER_UPDATE)
		budget.floor_per_agent = known.get(RLKeys.FLOOR)
		budget.allow_larger = known.get(RLKeys.ALLOW_LARGER)
		return budget


	## True when the entry's stored budget agrees with every part known here.
	func matches(stored: Variant) -> bool:
		if not stored is Dictionary:
			return false
		return _agrees(steps_per_update, stored.get(RLKeys.STEPS_PER_UPDATE)) and _agrees(floor_per_agent, stored.get(RLKeys.FLOOR)) \
				and (allow_larger == null or bool(stored.get(RLKeys.ALLOW_LARGER, false)) == bool(allow_larger))


	static func _agrees(known: Variant, stored: Variant) -> bool:
		return known == null or (stored != null and int(stored) == int(known))


## One scene's measured layout.
class RLEntry:
	var workers := 0
	var copies := 0
	## The speed against one process.
	var speedup := 0.0
	## Unix seconds.
	var calibrated_at := 0
	## What the copy-isolation check found for these copies, and why (empty when it needs no reason).
	var isolation := RLRunWorkers.Isolation.UNCHECKED
	var isolation_reason := ""


	## "6 × 16".
	func layout_text() -> String:
		return WorkerWords.trial_layout(workers, copies)


	## "6 × 16 · calibrated 14:02" (the day too when it was not today).
	func menu_text(now_unix := Time.get_unix_time_from_system()) -> String:
		var when := WorkerWords.calibrated(calibrated_at, now_unix).trim_prefix("today ")
		return WorkerWords.SEPARATOR.join([layout_text(), "calibrated " + when])


	## "Measured today 14:02 · 4.1× one process."
	func measured_text(now_unix := Time.get_unix_time_from_system()) -> String:
		var text := "Measured %s%s%s one process." % [WorkerWords.calibrated(calibrated_at, now_unix), WorkerWords.SEPARATOR,
				WorkerWords.speedup(speedup)]
		var checked := WorkerWords.isolation_words(isolation, isolation_reason)
		return text if checked.is_empty() else text + " " + checked


## The entry for `scene` (a res:// path) measured on this machine's core count by this plugin version, while the same
## numbers were held as `fixed_workers` and `fixed_copies` (0 for a number left to calibration, as a node's Auto) and under
## `budget` (null: not compared), or null when there is none: a layout measured otherwise is not the one the next run
## would use.
static func find(scene: String, fixed_workers := 0, fixed_copies := 0, budget: RLBudget = null, path := PATH,
		cores := OS.get_processor_count(), plugin := PluginInfo.VERSION) -> RLEntry:
	if scene.is_empty() or not FileAccess.file_exists(path):
		return null
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if not data is Dictionary or int(data.get(RLKeys.VERSION, 0)) != VERSION:
		return null
	for item: Variant in data.get(RLKeys.ENTRIES, []):
		if not item is Dictionary or item.get(RLKeys.SCENE, "") != scene or int(item.get(RLKeys.CORES, 0)) != cores \
				or str(item.get(RLKeys.PLUGIN, "")) != plugin:
			continue
		if int(item.get(RLKeys.FIXED_WORKERS, 0)) != fixed_workers or int(item.get(RLKeys.FIXED_COPIES, 0)) != fixed_copies:
			continue
		if budget == null or budget.matches(item.get(RLKeys.BUDGET)):
			return _entry(item)
	return null


static func _entry(data: Dictionary) -> RLEntry:
	var entry := RLEntry.new()
	entry.workers = int(data.get(RLKeys.WORKERS, 0))
	entry.copies = int(data.get(RLKeys.COPIES, 0))
	entry.speedup = float(data.get(RLKeys.SPEEDUP, 0.0))
	entry.calibrated_at = int(data.get(RLKeys.CALIBRATED_AT, 0))
	entry.isolation = RLRunWorkers.Isolation.get(str(data.get(RLKeys.ISOLATION, "unchecked")).to_upper(), RLRunWorkers.Isolation.UNCHECKED)
	entry.isolation_reason = str(data.get(RLKeys.ISOLATION_REASON, ""))
	return entry
