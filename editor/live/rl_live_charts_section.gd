@tool
class_name RLLiveChartsSection
extends RLLiveSection
## The live charts of the run that trains now: the Runs page's charts (the episode reward with a marker at each lesson
## change, and a small chart for every other metric the run writes) over this one run. They grow as the run's metrics
## file does: poll() reads what was added.

const LiveRunSet := preload("res://addons/godot_rl/editor/live/live_run_set.gd")
const RunCharts := preload("res://addons/godot_rl/editor/runs/run_charts.gd")

var run_set := LiveRunSet.new()
var charts: RunCharts

var _context: RLEditorContext


func title() -> String:
	return "Charts"


func order() -> int:
	return 0


func place() -> Place:
	return Place.MAIN


func heading() -> String:
	return ""


func build(context: RLEditorContext) -> Control:
	_context = context
	charts = RunCharts.new(run_set)
	charts.size_flags_vertical = Control.SIZE_EXPAND_FILL
	return charts


func show_run(run: LiveRun) -> void:
	run_set.follow(run.folder(), _context.runs)


func poll() -> void:
	run_set.poll()
