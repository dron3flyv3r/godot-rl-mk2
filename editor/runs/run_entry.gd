@tool
extends RefCounted
## One run as the Runs page tracks it: the run folder, its colour (the same in every chart and list), whether it is shown
## in the charts, and its metrics, read lazily and then only as they grow. Whether it is live and how its state is
## worded are the run folder's and FinishWords'. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const MetricsReader := preload("res://addons/godot_rl/editor/common/metrics_reader.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")

var run: RunFolder
## Which of the run colours (RLTheme.run) this run has.
var color_index := 0
var shown := true
## What the training game reports about this run while it trains (its session, the Academy's status, paused or not);
## null when no game that trains it is attached.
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


func progress() -> RLRunProgress:
	return run.section(RLRunProgress)


func description() -> RLRunDescription:
	return run.section(RLRunDescription)


func is_live() -> bool:
	return run.is_live()


## "Training", "Interrupted" or how the run ended ("Goal reached", "Stopped", ...): FinishWords.of_run.
func state_word() -> String:
	return FinishWords.of_run(run)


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
