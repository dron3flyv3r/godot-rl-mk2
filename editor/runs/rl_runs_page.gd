@tool
class_name RLRunsPage
extends RLScreenPage
## The Runs page of the GodotRL screen: every run the project's runs folder holds, in a list at the side (the runs that
## train now pinned on top, the others by scene and behavior, each with its colour square that shows or hides it in the
## charts; the list collapses to a rail of squares, and stays so for this user), and the chosen run beside it (its header
## and actions over its tabs). A run that trains is a run with live data: its game's reports (the run set follows the
## hub) and, while the page is shown, a timer that reads what it wrote since move its numbers, and a finished run looks
## the same as a live one. The run of a training launch from the editor is chosen and the page comes forward as soon as
## the run has a folder. With no run at all the page offers the launcher's default entry (Train) instead.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunList := preload("res://addons/godot_rl/editor/runs/run_list.gd")
const RunView := preload("res://addons/godot_rl/editor/runs/run_view.gd")
const SideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const IconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")
const RunsEmptyState := preload("res://addons/godot_rl/editor/runs/runs_empty_state.gd")
const LauncherEntries := preload("res://addons/godot_rl/editor/shell/launcher_entries.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

## Seconds between two reads of the live runs' files.
const POLL_SECONDS := 1.0
## Every this many polls the runs folder is scanned again, for a run another process started.
const POLLS_PER_SCAN := 10
const REFRESH_ICON := &"Reload"
const REFRESH_TEXT := "Refresh"
const REFRESH_TOOLTIP := "Read the runs folder again"

## Whether this user collapsed the run list to its rail.
static var list_collapsed := RLUiStateKey.new(&"runs/list_collapsed", false)

var run_set := RunSet.new()
var side_list: SideList
var list: RunList
var view: RunView
## Shown instead of the run view while there is no run.
var empty: RunsEmptyState
var refresh_button: IconButton
## Made with the page's controls: a page that is found but never built owns no node.
var poll_timer: Timer

var _context: RLEditorContext
var _polls := 0
var _train_entry: RLLauncherEntry


func title() -> String:
	return "Runs"


func order() -> int:
	return 10


func icon_name() -> StringName:
	return &"Curve"


func build(context: RLEditorContext) -> Control:
	_context = context
	side_list = SideList.new()
	side_list.set_collapsed(context.editor.project_state(list_collapsed))
	side_list.collapsed_changed.connect(func(collapsed: bool) -> void:
		context.editor.set_project_state(list_collapsed, collapsed))
	list = RunList.new(run_set, side_list)
	view = RunView.new(run_set, context)
	view.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	view.runs_changed.connect(refresh)
	empty = RunsEmptyState.new()
	empty.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	empty.train_requested.connect(_train)
	_train_entry = LauncherEntries.default_of(context)
	var area := HBoxContainer.new()
	area.add_child(side_list)
	area.add_child(VSeparator.new())
	area.add_child(view)
	area.add_child(empty)
	poll_timer = Timer.new()
	poll_timer.wait_time = POLL_SECONDS
	poll_timer.timeout.connect(poll)
	area.add_child(poll_timer)
	run_set.follow(context.hub, context.runs)
	run_set.launched_run_chosen.connect(func() -> void: context.show_page(get_script()))
	run_set.list_changed.connect(_update_empty)
	context.hub.launch_changed.connect(_update_empty)
	context.scene_to_train_changed.connect(_update_empty)
	context.run_requested.connect(show_run)
	_update_empty()
	return area


func build_toolbar(_context_: RLEditorContext) -> Control:
	var bar := HBoxContainer.new()
	bar.alignment = BoxContainer.ALIGNMENT_END
	refresh_button = IconButton.new(REFRESH_ICON, REFRESH_TEXT, REFRESH_TOOLTIP)
	refresh_button.pressed.connect(refresh)
	bar.add_child(refresh_button)
	return bar


func shown() -> void:
	refresh()
	poll_timer.start()
	view.set_active(true)


func hidden() -> void:
	poll_timer.stop()
	view.set_active(false)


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


## Reads what live runs wrote since the last poll; the tab on screen reads what it shows.
func poll() -> void:
	_polls += 1
	if _polls % POLLS_PER_SCAN == 0:
		refresh()
	run_set.poll()
	view.poll()


## With no run the empty state takes the run view's place: Train, or that the launched run starts.
func _update_empty() -> void:
	var none := run_set.entries.is_empty()
	empty.visible = none
	view.visible = not none
	if not none:
		return
	if _context.hub.launcher.state == LauncherStatus.LauncherState.TRAINING:
		empty.show_starting()
	elif _train_entry == null:
		empty.show_idle(null, "", "")
	else:
		empty.show_idle(_train_entry, _train_entry.disabled_reason(_context), _train_entry.detail(_context))


func _train() -> void:
	if _train_entry != null and _train_entry.is_enabled(_context):
		_train_entry.activate(_context)
