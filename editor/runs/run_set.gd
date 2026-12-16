@tool
extends RefCounted
## The runs the Runs page works with and what is chosen among them: every run of the run library as a RunEntry (kept
## from one refresh to the next, so a run keeps its colour, its shown flag and its metrics reader), the selected run,
## and the group (scene and behavior) the charts compare. Controls listen to its signals and change only what changed.
## Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const AcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")

## Runs were added or removed, or one started or stopped being live.
signal list_changed()
signal selection_changed()
## A run was shown or hidden in the charts, or the group the charts compare changed.
signal shown_changed()
## Metric points arrived for a shown run.
signal points_arrived()
## A live run's run.json changed (its progress, its models).
signal live_updated()

var entries: Array[RunEntry] = []
var selected: RunEntry
## The group the charts compare: its scene and behavior.
var focus_scene := ""
var focus_behavior := ""

var _by_key := {}


## Reads the run library again (the folder is scanned); runs that were there keep their entry.
func refresh(library: RunLibrary) -> void:
	library.refresh()
	var before := _live_keys()
	var kept := {}
	var next: Array[RunEntry] = []
	for i in library.runs.size():
		var run: RunFolder = library.runs[i]
		var entry: RunEntry = _by_key.get(run.path)
		var color_index := library.runs.size() - 1 - i
		if entry == null:
			entry = RunEntry.new(run, color_index)
			entry.shown = _is_in_focus(entry) if has_focus() else true
		else:
			entry.adopt(run)
			entry.color_index = color_index
		kept[run.path] = entry
		next.append(entry)
	var changed := next.size() != entries.size() or before != _live_keys(next)
	if not changed:
		for i in next.size():
			changed = changed or next[i] != entries[i]
	entries = next
	_by_key = kept
	if selected == null or not entries.has(selected):
		_choose_initial()
	if changed:
		list_changed.emit()


func has_focus() -> bool:
	return not focus_behavior.is_empty() or not focus_scene.is_empty()


func shown_entries() -> Array[RunEntry]:
	var found: Array[RunEntry] = []
	for entry in entries:
		if entry.shown:
			found.append(entry)
	return found


func live_entries() -> Array[RunEntry]:
	var found: Array[RunEntry] = []
	for entry in entries:
		if entry.is_live():
			found.append(entry)
	return found


func entry_of(path: String) -> RunEntry:
	return _by_key.get(path)


## Chooses a run. Another group than the charts compare moves the charts to it: its runs are shown, the others hidden.
func select(entry: RunEntry) -> void:
	if entry == selected:
		return
	selected = entry
	if entry != null and not _is_in_focus(entry):
		focus_on(entry)
	selection_changed.emit()


func set_shown(entry: RunEntry, shown: bool) -> void:
	if entry.shown == shown:
		return
	entry.shown = shown
	shown_changed.emit()


## The charts compare the group of `entry`: its runs are shown, every other run hidden.
func focus_on(entry: RunEntry) -> void:
	focus_scene = entry.run.scene
	focus_behavior = entry.run.behavior
	for each in entries:
		each.shown = _is_in_focus(each)
	shown_changed.emit()


## True when the Academy reports a run folder that is unknown here or that this page thought was finished.
func needs_refresh(status: AcademyStatus) -> bool:
	for session in status.sessions:
		if session.folder.is_empty():
			continue
		var entry := entry_of(ProjectSettings.globalize_path(session.folder).simplify_path())
		if entry == null or not entry.is_live():
			return true
	return false


## Reads what live runs wrote since the last poll.
func poll() -> void:
	var before := _live_keys()
	var points := 0
	var live_seen := false
	for entry in entries:
		if entry.run.is_running():
			live_seen = true
			points += entry.poll()
	if before != _live_keys():
		list_changed.emit()
	if live_seen:
		live_updated.emit()
	if points > 0:
		points_arrived.emit()


func _choose_initial() -> void:
	var live := live_entries()
	var choice: RunEntry = live[0] if not live.is_empty() else (entries[0] if not entries.is_empty() else null)
	selected = null
	if choice != null:
		focus_on(choice)
	selected = choice
	selection_changed.emit()


func _is_in_focus(entry: RunEntry) -> bool:
	return entry.run.scene == focus_scene and entry.run.behavior == focus_behavior


func _live_keys(among: Array[RunEntry] = entries) -> PackedStringArray:
	var keys := PackedStringArray()
	for entry in among:
		if entry.is_live():
			keys.append(entry.key())
	return keys
