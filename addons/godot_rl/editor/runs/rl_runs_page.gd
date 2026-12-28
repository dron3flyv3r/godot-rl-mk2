@tool
class_name RLRunsPage
extends RLScreenPage
## The Runs page of the GodotRL screen: every run the project's runs folder holds, in a list at the side (the runs that
## train now pinned on top, the others by scene and behavior, each with its colour square that shows or hides it in the
## charts; the list collapses to a rail of squares; what this user hid or collapsed stays so), and the chosen run beside
## it (its header and actions over its tabs). A run that trains is a run with live data: its game's reports (the run set follows the
## hub) and, while the page is shown, a timer that reads what it wrote since move its numbers, and a finished run looks
## the same as a live one. While the page is not on screen nothing is drawn; it catches up when it comes back. The run
## of a training launch from the editor is chosen and the page comes forward as soon as the run has a folder;
## context.show_run() chooses a run, at a tab and a target of that tab. An action that changed files on disk
## (context.files_changed) has the runs read again. With no run at all the page offers the launcher's default entry
## (Train) instead.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunList := preload("res://addons/godot_rl/editor/runs/run_list.gd")
const RLRunView := preload("res://addons/godot_rl/editor/runs/run_view.gd")
const RLSideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const RefreshToolbar := preload("res://addons/godot_rl/editor/ui/refresh_toolbar.gd")
const RLIconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")
const RLRunsEmptyState := preload("res://addons/godot_rl/editor/runs/runs_empty_state.gd")
const LauncherEntries := preload("res://addons/godot_rl/editor/shell/launcher_entries.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

## Seconds between two reads of the live runs' files.
const POLL_SECONDS := 1.0
## Every this many polls the runs folder is scanned again, for a run another process started.
const POLLS_PER_SCAN := 10
const REFRESH_TOOLTIP := "Read the runs folder again"

## Whether this user collapsed the run list to its rail.
static var list_collapsed := RLUiStateKey.new(&"runs/list_collapsed", false)

## Made with the page's controls, as it reads what the editor kept.
var run_set: RLRunSet
var side_list: RLSideList
var list: RLRunList
var view: RLRunView
## Shown instead of the run view while there is no run.
var empty: RLRunsEmptyState
var refresh_button: RLIconButton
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
	run_set = RLRunSet.new(context.editor)
	side_list = RLSideList.new()
	side_list.remember_collapsed(context.editor, list_collapsed)
	list = RLRunList.new(run_set, side_list)
	view = RLRunView.new(run_set, context)
	view.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	context.files_changed.connect(refresh)
	empty = RLRunsEmptyState.new()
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
	var bar := RefreshToolbar.new(REFRESH_TOOLTIP, refresh)
	refresh_button = bar.refresh_button
	return bar


func shown() -> void:
	refresh()
	list.set_active(true)
	view.set_active(true)
	poll_timer.start()


func hidden() -> void:
	poll_timer.stop()
	list.set_active(false)
	view.set_active(false)


## Chooses the run whose behavior folder is `run_path` and makes this page the screen's (the run list is read again
## first, for a run that just started), at its tab of script `tab` (null: the tab on screen), which brings `target`
## forward (null: nothing).
func show_run(run_path: String, tab: Script = null, target: Variant = null) -> void:
	refresh()
	var entry := run_set.entry_of(run_path)
	if entry == null:
		return
	run_set.select(entry)
	_context.show_page(get_script())
	view.open(tab, target)


## Reads the runs folder again.
func refresh() -> void:
	run_set.refresh(_context.runs)


## Reads what live runs wrote since the last poll; the tab on screen reads what it shows.
func poll() -> void:
	_polls += 1
	if _polls % POLLS_PER_SCAN == 0:
		run_set.rescan()
	run_set.poll()
	view.poll()


## With no run the empty state takes the run view's place: Train, or that the launched run starts.
func _update_empty() -> void:
	var none := run_set.entries.is_empty()
	empty.visible = none
	view.visible = not none
	if not none:
		return
	if _context.hub.launcher.state == RLLauncherStatus.RLLauncherState.TRAINING:
		empty.show_starting()
	elif _train_entry == null:
		empty.show_idle(null, "", "")
	else:
		empty.show_idle(_train_entry, _train_entry.disabled_reason(_context), _train_entry.detail(_context))


func _train() -> void:
	if _train_entry != null and _train_entry.is_enabled(_context):
		_train_entry.activate(_context)
