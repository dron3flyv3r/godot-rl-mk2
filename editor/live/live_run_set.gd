@tool
extends "res://addons/godot_rl/editor/runs/run_set.gd"
## The charts of the Live page are the Runs page's charts over a set of one run: the session that trains now. follow()
## names that run's folder (a session reports it as soon as it has one; the run's files may come a moment later, so it
## is asked again until they are there); poll() reads what the run wrote since. Preloaded, no class_name.

var _live: RunEntry
var _folder := ""


## Shows the run in `folder` (absolute) alone; nothing when there is none yet or the folder holds no run.
func follow(folder: String) -> void:
	if folder == _folder and _live != null:
		return
	var run: RunFolder = RunFolder.open(folder) if not folder.is_empty() else null
	if run == null and _live == null:
		_folder = folder
		return
	_folder = folder
	_live = RunEntry.new(run, 0) if run != null else null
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
		follow(_folder)
		return
	if _live.poll() > 0:
		points_arrived.emit()
