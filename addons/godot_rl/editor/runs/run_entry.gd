@tool
extends RefCounted
## One run as the Runs page tracks it, and the subject of everything that shows a run (its tabs, cards, actions, stat
## tiles, Models card rows): the run folder, its colour (the same in every chart and list), whether it is shown in the
## charts, its metrics (read lazily and then only as they grow), what the game this editor follows reports while it
## trains it (live), and its workers' speeds from those reports. This is the one place that says whether the run trains
## (is_live), is paused, is to be polled and how its state is worded. A run trains when that game reports it or, for a
## run trained outside the editor, when its run.json was written a moment ago; a run whose report from that game ended
## while its run.json still says running (the game crashed or was killed) is interrupted, not live. revision counts the
## changes to what the run shows, so a view shows it again only when it moved. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunGroup := preload("res://addons/godot_rl/editor/runs/run_group.gd")
const RLMetricsReader := preload("res://addons/godot_rl/editor/common/metrics_reader.gd")
const FinishWords := preload("res://addons/godot_rl/editor/common/finish_words.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const RLLiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const WorkerSpeeds := preload("res://addons/godot_rl/editor/runs/live/worker_speeds.gd")

const UNKNOWN_SCENE := "unknown scene"

var run: RLRunFolder
## Which of the run colours (RLTheme.run) this run has.
var color_index := 0
var shown := true
## What the game this editor follows reports about this run while it trains it (its session, the Academy's status,
## paused or not); null when that game does not train it. Set through take_report().
var live: RLLiveRun
## How fast each worker trained, from every report of the game that trains the run here.
var worker_speeds := WorkerSpeeds.new()
## Grows whenever what the run shows may have changed (a report, a new run.json or metric points, a refresh).
var revision := 0

var _metrics: RLMetricsReader
## The `updated` of run.json when the followed game's report of the run ended; empty while it did not end. A run.json
## still running and written no later than that is the ended game's last word: the run is interrupted.
var _ended_at := ""


func _init(run_: RLRunFolder, color_index_: int) -> void:
	run = run_
	color_index = color_index_


## A newer reading of the same run folder (run.json read again); the metrics reader is kept.
func adopt(newer: RLRunFolder) -> void:
	if not newer.reads_like(run):
		revision += 1
	run = newer


## What it shows may have changed on disk (its models, its files, what uses them): views show it again.
func mark_changed() -> void:
	revision += 1


## The followed game's report of the run now (null: that game does not train it). When the report ends, run.json is read
## again: it says how the run ended.
func take_report(report: RLLiveRun) -> void:
	var ended := live != null and report == null
	live = report
	if report != null:
		_ended_at = ""
		worker_speeds.record(report)
		revision += 1
	elif ended:
		catch_up()
		_ended_at = run.updated if run.is_running() else ""
		revision += 1


func key() -> String:
	return run.path


## The name as a list shows it (a timestamp name is cut to its day and minute).
func name() -> String:
	return run.short_name


## The whole name: for a tooltip or a heading.
func full_name() -> String:
	return run.run_name


## The scene's file name, or UNKNOWN_SCENE when the run does not say.
func scene_label() -> String:
	return run.scene.get_file() if not run.scene.is_empty() else UNKNOWN_SCENE


## The behavior of the scene this run trained: what one set of charts compares.
func group() -> RLRunGroup:
	return RLRunGroup.of(run)


## The newest reading of the section `reader` reads (RLRunProgress, RLRunWorkers, or a section of an extension's own):
## the game's latest report while the run trains here, else its run.json.
func section(reader: Script) -> RLRunSection:
	return live.section(reader) if live != null else run.section(reader)


func progress() -> RLRunProgress:
	return section(RLRunProgress)


func description() -> RLRunDescription:
	return section(RLRunDescription)


## How much of its budget the run trained ("42 %"); LiveText.UNKNOWN without a budget.
func percent_text() -> String:
	return LiveText.percent(progress())


## True while the run trains: the game this editor follows trains it, or its run.json was written a moment ago (a run
## trained outside the editor) and is not what a game that stopped reporting it left behind.
func is_live() -> bool:
	return is_trained_here() or (run.is_live() and not _is_left_behind())


## True while the game this editor follows trains the run: it can be paused and stopped from here.
func is_trained_here() -> bool:
	return live != null


## True while the game this editor follows trains the run and is paused.
func is_paused() -> bool:
	return live != null and live.paused


## Whether reading its files again can change what it shows: it trains here, or its run.json says running and was
## written a moment ago (a late last word of a game that ended included). An interrupted or ended run is not polled.
func needs_polling() -> bool:
	return is_trained_here() or run.is_live()


## "Training" or "Paused" while the game this editor follows trains it; "Interrupted" when its run.json still says
## running but no game writes it; else "Training" or how the run ended ("Goal reached", "Stopped", ...).
func state_word() -> String:
	if is_trained_here():
		return ActiveWords.of(is_paused())
	if _is_left_behind():
		return FinishWords.INTERRUPTED
	return FinishWords.of_run(run)


## The metrics, read up to the end of the file the first time they are asked for.
func metrics() -> RLMetricsReader:
	if _metrics == null:
		_metrics = RLMetricsReader.new(run.metrics_path())
		_metrics.poll()
	return _metrics


## Reads what the run wrote since, while it needs_polling(): run.json again and the new metric points. Returns the new
## points; revision grows when run.json changed or points arrived.
func poll() -> int:
	if not needs_polling():
		return 0
	return _read_again()


## Reads the run again now, whatever it said last (the game that trained it ended, so run.json says how): run.json and
## the new metric points. Returns the new points.
func catch_up() -> int:
	return _read_again()


func _read_again() -> int:
	var reads := run.reads_changed
	run.reload()
	var points := _metrics.poll() if _metrics != null else 0
	if points > 0 or run.reads_changed != reads:
		revision += 1
	return points


## Its run.json says running, as the followed game's last report of it left it: that game ended without saying how.
func _is_left_behind() -> bool:
	return not _ended_at.is_empty() and run.is_running() and run.updated == _ended_at
