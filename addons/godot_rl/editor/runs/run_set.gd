@tool
extends RefCounted
## The runs the Runs page works with and what is chosen among them: every run of the run library as a RunEntry (kept
## from one refresh to the next, so a run keeps its colour, its shown flag and its metrics reader), the selected run,
## and the group (scene and behavior) the charts compare. Once it follows the editor's hub (follow()) it also knows the
## runs the game the editor follows trains: each gets that game's report (RLRunEntry.take_report), cleared when the game
## stops or the session ends, and a run folder the game reports that is not known yet is read at once. live_updated says
## that some run moved (its RLRunEntry.revision grew); nothing is said when nothing moved. A run that starts
## training is chosen unless the user chose another; the run of a training launch from the editor is chosen as soon as
## it reports its folder (launched_run_chosen). Controls listen to its signals and change only what changed. Preloaded,
## no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLRunGroup := preload("res://addons/godot_rl/editor/runs/run_group.gd")
const RLHiddenRuns := preload("res://addons/godot_rl/editor/runs/hidden_runs.gd")
const RLRunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
const RLLiveRun := preload("res://addons/godot_rl/editor/runs/live/live_run.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RLEditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")

## Runs were added or removed, or one started or stopped training.
signal list_changed()
signal selection_changed()
## A run was shown or hidden in the charts, or the group the charts compare changed.
signal shown_changed()
## Metric points arrived for a shown run.
signal points_arrived()
## A run moved (its RLRunEntry.revision grew): its run.json changed, metric points arrived, its game reported, or the runs
## were refreshed.
signal live_updated()
## The run of a training launch from the editor reported its folder and is chosen now: its page comes forward.
signal launched_run_chosen()

var entries: Array[RLRunEntry] = []
var selected: RLRunEntry
## The group the charts compare; null before any run was chosen.
var focus: RLRunGroup

var _by_key := {}
## What the user turned off, kept beyond this set.
var _hidden: RLHiddenRuns
var _hub: RLEditorHub
var _library: RLRunLibrary
## True while the selected run is the one the user chose: a run that starts training does not take its place.
var _chosen_by_user := false
## The training launch from the editor whose run is to be chosen once it reports its folder; null for none.
var _awaited_launch: RLLaunchRequest
## The launch request seen last, so each launch is awaited once.
var _seen_launch: RLLaunchRequest


func _init(editor := RLEditorPort.new()) -> void:
	_hidden = RLHiddenRuns.new(editor)


## Follows the game `hub` follows from now on: its training reports and its launches. A launch already going is not
## awaited. `library` is read again when the game reports a run folder this set does not know.
func follow(hub: RLEditorHub, library: RLRunLibrary) -> void:
	_hub = hub
	_library = library
	_seen_launch = hub.launcher.request
	hub.message_received.connect(_on_message)
	hub.launch_changed.connect(_on_launch_changed)


## Reads the run library again (the folder is scanned); runs that were there keep their entry. Every run is shown again
## (what is on disk may have changed: its models, what uses them).
func refresh(library: RLRunLibrary) -> void:
	_library = library
	_sync(true, true)


## Scans the runs folder again for a run another process started; the runs known are not shown again unless they moved.
func rescan() -> void:
	if _library != null:
		_sync(true)


func shown_entries() -> Array[RLRunEntry]:
	var found: Array[RLRunEntry] = []
	for entry in entries:
		if entry.shown:
			found.append(entry)
	return found


## The runs that train now (RLRunEntry.is_live()), as the run list pins them under Training now.
func live_entries() -> Array[RLRunEntry]:
	var found: Array[RLRunEntry] = []
	for entry in entries:
		if entry.is_live():
			found.append(entry)
	return found


func entry_of(path: String) -> RLRunEntry:
	return _by_key.get(path)


## The runs of the group the charts compare.
func focused_entries() -> Array[RLRunEntry]:
	return entries.filter(_is_in_focus)


## The user chooses a run (null: none). Another group than the charts compare moves the charts to it (focus_on()). A run
## the user turned off stays off. The run stays chosen when another starts training.
func select(entry: RLRunEntry) -> void:
	_chosen_by_user = entry != null
	_choose(entry)


func set_shown(entry: RLRunEntry, shown: bool) -> void:
	if entry.shown == shown:
		return
	entry.shown = shown
	if _is_in_focus(entry):
		_hidden.keep([entry], not shown)
	shown_changed.emit()


## Turns every run of the group the charts compare on, or every run off, those of other groups too.
func set_all_shown(shown: bool) -> void:
	for entry in entries:
		entry.shown = shown and (entry.shown or _is_in_focus(entry))
	_hidden.keep(focused_entries(), not shown)
	shown_changed.emit()


## The charts compare the group of `entry`: its runs are shown but for those the user turned off, every other run hidden.
func focus_on(entry: RLRunEntry) -> void:
	focus = entry.group()
	for each in entries:
		each.shown = _is_shown_at_first(each)
	shown_changed.emit()


## Reads what the runs that can still change (RLRunEntry.needs_polling) wrote since the last poll.
func poll() -> void:
	var before := _live_keys()
	var revisions := _revision_total()
	var points := 0
	for entry in entries:
		points += entry.poll()
	_choose_started(before)
	if before != _live_keys():
		list_changed.emit()
	if revisions != _revision_total():
		live_updated.emit()
	if points > 0:
		points_arrived.emit()


## Brings everything up to date: the runs folder when `scan_folder` (every run known shown again when `reread`), every
## entry's report from the followed game, the chosen run; then says what changed.
func _sync(scan_folder: bool, reread := false) -> void:
	var before := _live_keys()
	var revisions := _revision_total()
	if reread:
		for entry in entries:
			entry.mark_changed()
	var changed := _read(_library) if scan_folder else false
	_take_reports()
	if (selected == null and not entries.is_empty()) or (selected != null and not entries.has(selected)):
		_choose_initial()
	else:
		_choose_started(before)
	_choose_launched()
	if changed or before != _live_keys():
		list_changed.emit()
	if changed or revisions != _revision_total():
		live_updated.emit()


## Reads the library again into entries; true when the runs or their order changed.
func _read(library: RLRunLibrary) -> bool:
	library.refresh()
	var kept := {}
	var next: Array[RLRunEntry] = []
	for run in library.runs:
		var entry: RLRunEntry = _by_key.get(run.path)
		var color_index := library.color_index_of(run)
		if entry == null:
			entry = RLRunEntry.new(run, color_index)
			entry.shown = _is_shown_at_first(entry)
		else:
			entry.adopt(run)
			entry.color_index = color_index
		kept[run.path] = entry
		next.append(entry)
	var changed := next.size() != entries.size()
	if not changed:
		for i in next.size():
			changed = changed or next[i] != entries[i]
	entries = next
	_by_key = kept
	return changed


## Gives every entry what the followed game reports about it now (RLRunEntry.take_report).
func _take_reports() -> void:
	var reports := _reports()
	for entry in entries:
		entry.take_report(reports.get(entry.key()))


## The followed game's active sessions by their run folder: none while it does not train (a scene check never does).
func _reports() -> Dictionary:
	var found := {}
	if _hub == null:
		return found
	var launcher := _hub.launcher
	if launcher.state != RLLauncherStatus.RLLauncherState.TRAINING or launcher.status == null:
		return found
	for session in launcher.status.sessions:
		if session.is_active() and not session.folder.is_empty():
			var report := RLLiveRun.new(session, launcher.status, launcher.paused)
			found[report.folder()] = report
	return found


## True when the game reports an active session whose run folder is unknown here or was read as not running (a run
## resumed): the runs folder is read again.
func _needs_scan(status: RLAcademyStatus) -> bool:
	for session in status.sessions:
		if not session.is_active() or session.folder.is_empty():
			continue
		var entry := entry_of(ProjectSettings.globalize_path(session.folder).simplify_path())
		if entry == null or not entry.run.is_running():
			return true
	return false


func _choose(entry: RLRunEntry) -> void:
	if entry == selected:
		return
	selected = entry
	if entry != null and not _is_in_focus(entry):
		focus_on(entry)
	selection_changed.emit()


func _choose_initial() -> void:
	var live := live_entries()
	var choice: RLRunEntry = live[0] if not live.is_empty() else (entries[0] if not entries.is_empty() else null)
	selected = null
	_chosen_by_user = false
	if choice != null:
		focus_on(choice)
	selected = choice
	selection_changed.emit()


## A run that started training since `before` (the keys of the runs that trained then) is chosen, unless the user
## chose the run shown.
func _choose_started(before: PackedStringArray) -> void:
	if _chosen_by_user:
		return
	for entry in entries:
		if entry.is_live() and not before.has(entry.key()):
			_choose(entry)
			return


## The awaited launch's run is chosen once the game trains it.
func _choose_launched() -> void:
	if _awaited_launch == null:
		return
	if _hub.launcher.request != _awaited_launch:
		_awaited_launch = null
		return
	for entry in entries:
		if entry.is_trained_here():
			_awaited_launch = null
			_chosen_by_user = false
			_choose(entry)
			launched_run_chosen.emit()
			return


func _is_in_focus(entry: RLRunEntry) -> bool:
	return focus != null and focus.has(entry.run)


## Until the user clicks its square: a run of another group is only shown when they add it.
func _is_shown_at_first(entry: RLRunEntry) -> bool:
	return (focus == null or _is_in_focus(entry)) and not _hidden.has(entry)


func _revision_total() -> int:
	var total := 0
	for entry in entries:
		total += entry.revision
	return total


func _live_keys() -> PackedStringArray:
	var keys := PackedStringArray()
	for entry in entries:
		if entry.is_live():
			keys.append(entry.key())
	return keys


func _on_message(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport:
		_sync(_library != null and _needs_scan(message.status))


func _on_launch_changed() -> void:
	var request := _hub.launcher.request
	if request != _seen_launch:
		_seen_launch = request
		var trains := request != null and RLLauncherStatus.state_of(request.mode) == RLLauncherStatus.RLLauncherState.TRAINING
		_awaited_launch = request if trains else null
	_sync(false)
