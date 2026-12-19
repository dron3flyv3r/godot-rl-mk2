@tool
extends RefCounted
## What this machine has measured for a scene: the calibrated layout RLMultiProcess keeps in user://godot_rl/layouts.json
## (written by GodotRL.Distributed.Calibration.LayoutCache). The editor reads it only to word the Train menu and the Inspector
## ("6 × 16 · calibrated 14:02", "measured today, 4.1× one process"), so it matches an entry by scene and core count and leaves the
## signature hash and the budget to the run, which measures again when they changed. Preloaded, no class_name.

const WorkerWords := preload("res://addons/godot_rl/editor/live/worker_words.gd")

## Where the file is. Mirrors GodotRL.Distributed.Calibration.LayoutCache.Format.
const PATH := "user://godot_rl/layouts.json"
## The file's version this reads.
const VERSION := 2


## The names in the file. Mirror GodotRL.Distributed.Calibration.LayoutCache.Keys.
class Keys:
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


## One scene's measured layout.
class Entry:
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


## The entry for `scene` (a res:// path) measured on this machine's core count while the same numbers were held as
## `fixed_workers` and `fixed_copies` (0 for a number left to calibration, as a node's Auto), or null when there is none:
## a layout measured with other numbers held is not the one the next run would use.
static func find(scene: String, fixed_workers := 0, fixed_copies := 0, path := PATH, cores := OS.get_processor_count()) -> Entry:
	if scene.is_empty() or not FileAccess.file_exists(path):
		return null
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if not data is Dictionary or int(data.get(Keys.VERSION, 0)) != VERSION:
		return null
	for item: Variant in data.get(Keys.ENTRIES, []):
		if not item is Dictionary or item.get(Keys.SCENE, "") != scene or int(item.get(Keys.CORES, 0)) != cores:
			continue
		if int(item.get(Keys.FIXED_WORKERS, 0)) == fixed_workers and int(item.get(Keys.FIXED_COPIES, 0)) == fixed_copies:
			return _entry(item)
	return null


static func _entry(data: Dictionary) -> Entry:
	var entry := Entry.new()
	entry.workers = int(data.get(Keys.WORKERS, 0))
	entry.copies = int(data.get(Keys.COPIES, 0))
	entry.speedup = float(data.get(Keys.SPEEDUP, 0.0))
	entry.calibrated_at = int(data.get(Keys.CALIBRATED_AT, 0))
	entry.isolation = RLRunWorkers.Isolation.get(str(data.get(Keys.ISOLATION, "unchecked")).to_upper(), RLRunWorkers.Isolation.UNCHECKED)
	entry.isolation_reason = str(data.get(Keys.ISOLATION_REASON, ""))
	return entry
