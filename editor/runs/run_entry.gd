@tool
extends RefCounted
## One run as the Runs page tracks it: the run folder, its colour (the same in every chart and list), whether it is shown
## in the charts, its metrics (read lazily and then only as they grow), and, while the game this editor follows trains
## it, what that game reports (live). A run trains when that game reports it or, for a run trained outside the editor,
## when its run.json was written a moment ago. How its state is worded is FinishWords'. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const MetricsReader := preload("res://addons/godot_rl/editor/common/metrics_reader.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const LiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")

var run: RunFolder
## Which of the run colours (RLTheme.run) this run has.
var color_index := 0
var shown := true
## What the game this editor follows reports about this run while it trains it (its session, the Academy's status,
## paused or not); null when that game does not train it. The run set keeps it.
var live: LiveRun

var _metrics: MetricsReader
var _settled := false


func _init(run_: RunFolder, color_index_: int) -> void:
	run = run_
	color_index = color_index_
	_settled = not run.is_running()


## A newer reading of the same run folder (run.json read again); the metrics reader is kept.
func adopt(newer: RunFolder) -> void:
	run = newer
	_settled = not run.is_running()


func key() -> String:
	return run.path


## The name as a list shows it (a timestamp name is cut to its day and minute).
func name() -> String:
	return run.short_name


## The whole name: for a tooltip or a heading.
func full_name() -> String:
	return run.run_name


## The newest reading of the section `reader` reads (RLRunProgress, RLRunWorkers, or a section of an extension's own):
## the game's latest report while the run trains here, else its run.json.
func section(reader: Script) -> RLRunSection:
	return live.section(reader) if live != null else run.section(reader)


func progress() -> RLRunProgress:
	return section(RLRunProgress)


func description() -> RLRunDescription:
	return section(RLRunDescription)


## True while the run trains: the game this editor follows trains it, or its run.json was written a moment ago (a run
## trained outside the editor).
func is_live() -> bool:
	return is_trained_here() or run.is_live()


## True while the game this editor follows trains the run: it can be paused and stopped from here.
func is_trained_here() -> bool:
	return live != null


## True while the game this editor follows trains the run and is paused.
func is_paused() -> bool:
	return live != null and live.paused


## "Training" or "Paused" while the game this editor follows trains it; else "Training", "Interrupted" or how the run
## ended ("Goal reached", "Stopped", ...): FinishWords.of_run.
func state_word() -> String:
	return ActiveWords.of(is_paused()) if is_trained_here() else FinishWords.of_run(run)


## The same behavior of the same scene (what one set of charts compares).
func is_in_group_of(other) -> bool:
	return run.scene == other.run.scene and run.behavior == other.run.behavior


## The metrics, read up to the end of the file the first time they are asked for.
func metrics() -> MetricsReader:
	if _metrics == null:
		_metrics = MetricsReader.new(run.metrics_path())
		_metrics.poll()
	return _metrics


func has_loaded_metrics() -> bool:
	return _metrics != null


## Reads what a live run wrote since: run.json again and the new metric points. Returns the new points; a settled run
## is read no more (the last read happened after it ended).
func poll() -> int:
	if _settled:
		return 0
	run.reload()
	_settled = not run.is_running()
	return _metrics.poll() if _metrics != null else 0


## Reads the run again now, whatever it said last (the game that trained it ended, so run.json says how): run.json and
## the new metric points. Returns the new points.
func catch_up() -> int:
	_settled = false
	return poll()
