@tool
extends RefCounted
## Every run under a runs folder (one timestamped folder per run, one folder per behavior inside, as the Academy
## writes them), for the runs list: newest first, grouped by scene and behavior, and the latest run of a scene
## (what "resume the last run" continues). refresh() scans again. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

var root := ""
## Every behavior run found, newest run first.
var runs: Array[RunFolder] = []


func _init(root_: String) -> void:
	root = root_


func refresh() -> void:
	runs.clear()
	var absolute := ProjectSettings.globalize_path(root)
	if not DirAccess.dir_exists_absolute(absolute):
		return
	var names := DirAccess.get_directories_at(absolute)
	names.sort()
	names.reverse()
	for run_name in names:
		for behavior in DirAccess.get_directories_at(absolute.path_join(run_name)):
			var run: RunFolder = RunFolder.open(absolute.path_join(run_name).path_join(behavior))
			if run != null:
				runs.append(run)


## scene -> behavior -> Array[RunFolder] (newest first).
func grouped() -> Dictionary:
	var groups := {}
	for run in runs:
		var by_behavior: Dictionary = groups.get_or_add(run.scene, {})
		var list: Array = by_behavior.get_or_add(run.behavior, [])
		list.append(run)
	return groups


func of_scene(scene: String) -> Array[RunFolder]:
	var found: Array[RunFolder] = []
	for run in runs:
		if run.scene == scene:
			found.append(run)
	return found


## The run folder (holding every behavior) of the scene's newest run, or empty.
func latest_run_of(scene: String) -> String:
	var found := of_scene(scene)
	return found[0].run_path() if not found.is_empty() else ""
