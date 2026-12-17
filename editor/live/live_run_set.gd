@tool
extends "res://addons/godot_rl/editor/runs/run_set.gd"
## The charts of the Live page are the Runs page's charts over a set of one run: the session that trains now. follow()
## names that run's folder (a session reports it as soon as it has one; the run's files may come a moment later, so it
## is asked again until they are there); poll() reads what the run wrote since. Preloaded, no class_name.

var _live: RunEntry
var _folder := ""
var _library: RunLibrary


## Shows the run in `folder` (absolute) alone, with the name and colour `library` gives it; nothing when there is none
## yet or the folder holds no run.
func follow(folder: String, library: RunLibrary) -> void:
	_library = library
	if folder == _folder and _live != null:
		if _follow_library():
			shown_changed.emit()
		return
	var run: RunFolder = RunFolder.open(folder) if not folder.is_empty() else null
	if run == null and _live == null:
		_folder = folder
		return
	_folder = folder
	_live = RunEntry.new(run, library.color_index_of_folder(folder)) if run != null else null
	_follow_library()
	entries.assign([_live] if _live != null else [])
	selected = _live
	focus_behavior = run.behavior if run != null else ""
	focus_scene = run.scene if run != null else ""
	shown_changed.emit()


func shown_entries() -> Array[RunEntry]:
	var found: Array[RunEntry] = []
	if _live != null:
		found.append(_live)
	return found


## Reads the run's new points; looks for the run's files again while there are none.
func poll() -> void:
	if _live == null:
		follow(_folder, _library)
		return
	if _live.poll() > 0:
		points_arrived.emit()


## Gives the live run the colour and list name the library has for it (they change when the library first reads the
## run); true when they changed.
func _follow_library() -> bool:
	if _live == null:
		return false
	var known := _library.run_at(_folder)
	var name := known.short_name if known != null else _live.run.short_name
	var color_index := _library.color_index_of_folder(_folder)
	if _live.color_index == color_index and _live.run.short_name == name:
		return false
	_live.color_index = color_index
	_live.run.short_name = name
	return true
