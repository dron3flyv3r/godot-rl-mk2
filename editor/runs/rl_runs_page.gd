@tool
class_name RLRunsPage
extends RLScreenPage
## The Runs page of the GodotRL screen: every run the project's runs folder holds, listed by scene and behavior with a
## colour each (sidebar); the charts of the runs shown, found from the metrics they wrote (middle); the chosen run's
## details, its actions and the values under the pointer (right). A run that trains shows its numbers move: while the
## page is shown, a timer reads what live runs wrote since, and a finished run looks the same as a live one.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunList := preload("res://addons/godot_rl/editor/runs/run_list.gd")
const RunCharts := preload("res://addons/godot_rl/editor/runs/run_charts.gd")
const RunDetails := preload("res://addons/godot_rl/editor/runs/run_details.gd")
const ChartCard := preload("res://addons/godot_rl/editor/runs/chart_card.gd")

## Seconds between two reads of the live runs' files.
const POLL_SECONDS := 1.0
## Every this many polls the runs folder is scanned again, for a run another process started.
const POLLS_PER_SCAN := 10

var run_set := RunSet.new()
var list: RunList
var charts: RunCharts
var details: RunDetails
## Made with the page's controls: a page that is found but never built owns no node.
var poll_timer: Timer

var _context: RLEditorContext
var _polls := 0


func title() -> String:
	return "Runs"


func order() -> int:
	return 10


func icon_name() -> StringName:
	return &"Curve"


func build_sidebar(context: RLEditorContext) -> Control:
	_context = context
	list = RunList.new(run_set)
	return list


func build(context: RLEditorContext) -> Control:
	_context = context
	charts = RunCharts.new(run_set)
	charts.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	details = RunDetails.new(run_set, context)
	charts.hover_changed.connect(_on_hover_changed)
	charts.hover_ended.connect(details.readout.show_idle)
	details.runs_changed.connect(refresh)
	var panel := ScrollContainer.new()
	panel.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	panel.add_child(details)
	details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var split := HSplitContainer.new()
	split.add_child(charts)
	split.add_child(panel)
	poll_timer = Timer.new()
	poll_timer.wait_time = POLL_SECONDS
	poll_timer.timeout.connect(poll)
	split.add_child(poll_timer)
	context.hub.message_received.connect(_on_message)
	context.run_requested.connect(show_run)
	return split


func shown() -> void:
	refresh()
	poll_timer.start()


func hidden() -> void:
	poll_timer.stop()


## Chooses the run whose behavior folder is `run_path` and makes this page the screen's (the run list is read again
## first, for a run that just started).
func show_run(run_path: String) -> void:
	refresh()
	var entry := run_set.entry_of(run_path)
	if entry == null:
		return
	run_set.select(entry)
	_context.show_page(get_script())


## Reads the runs folder again.
func refresh() -> void:
	run_set.refresh(_context.runs)


## Reads what live runs wrote since the last poll.
func poll() -> void:
	_polls += 1
	if _polls % POLLS_PER_SCAN == 0:
		refresh()
	run_set.poll()


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport and run_set.needs_refresh(message.status):
		refresh()


func _on_hover_changed(card: ChartCard, values: PackedFloat32Array) -> void:
	details.readout.show_values(card.chart.hover_lines()[0], card.header.title, card.series, values)
