@tool
extends RefCounted
## Every run under the runs folders it knows (one timestamped folder per run, one folder per behavior inside, as the
## Academy writes them), for the runs list: newest first, grouped by scene and behavior, and the latest run of a scene
## (what "resume the last run" continues). It starts with one folder and follows every other folder a run is written
## to (follow(), for an Academy whose Runs Folder is set elsewhere). refresh() scans again. It names the runs as a list
## shows them (short, and told apart over the whole library) and gives each run its colour, the same on every page that
## shows it: by the order the runs started, oldest first. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunNames := preload("res://addons/godot_rl/editor/common/run_names.gd")

const USER_FOLDER := "user://"

## The folder it starts with.
var root := ""
## Every runs folder it reads, `root` first (absolute paths).
var roots := PackedStringArray()
## Every behavior run found, newest run first.
var runs: Array[RLRunFolder] = []

## Behavior folder -> the run's colour index (RLTheme.run).
var _color_indices: Dictionary[String, int] = {}


func _init(root_: String) -> void:
	root = root_
	if not root.is_empty():
		add_root(root)


## Reads `folder` as a runs folder too; true when it is new.
func add_root(folder: String) -> bool:
	var absolute := ProjectSettings.globalize_path(folder).simplify_path()
	if absolute.is_empty() or roots.has(absolute):
		return false
	roots.append(absolute)
	return true


## Reads the runs folder that holds `behavior_folder` (<runs folder>/<run>/<behavior>, as a session reports it); true
## when that folder is new.
func follow(behavior_folder: String) -> bool:
	if behavior_folder.is_empty():
		return false
	return add_root(ProjectSettings.globalize_path(behavior_folder).simplify_path().get_base_dir().get_base_dir())


## A library over the same folders, scanned on its own.
func copy() -> RefCounted:
	var made: RefCounted = get_script().new(root)
	for folder in roots:
		made.add_root(folder)
	return made


func refresh() -> void:
	runs.clear()
	var run_folders: Array[String] = []
	for folder in roots:
		if DirAccess.dir_exists_absolute(folder):
			for run_name in DirAccess.get_directories_at(folder):
				run_folders.append(folder.path_join(run_name))
	run_folders.sort_custom(func(a: String, b: String) -> bool:
		return a.get_file() > b.get_file() or (a.get_file() == b.get_file() and a > b))
	for run_folder in run_folders:
		for behavior in DirAccess.get_directories_at(run_folder):
			var run: RLRunFolder = RLRunFolder.open(run_folder.path_join(behavior))
			if run != null:
				runs.append(run)
	_name_runs()
	_color_indices.clear()
	for i in runs.size():
		_color_indices[runs[i].path] = runs.size() - 1 - i


## Scans again when a session reports a behavior folder (absolute) that is not read yet; true when it did.
func catch_up(folders: PackedStringArray) -> bool:
	var unknown := false
	for folder in folders:
		if not folder.is_empty() and not _color_indices.has(folder):
			follow(folder)
			unknown = true
	if unknown:
		refresh()
	return unknown


## The run read from the behavior folder `folder` (absolute), or null.
func run_at(folder: String) -> RLRunFolder:
	for run in runs:
		if run.path == folder:
			return run
	return null


## Which run colour (RLTheme.run) `run` has: its place among the runs by the order they started, oldest first, so a new
## run leaves the colours of the others as they are.
func color_index_of(run: RLRunFolder) -> int:
	return color_index_of_folder(run.path)


## The colour index of the run in the behavior folder `folder` (absolute); a run not read yet (it has no run.json yet)
## started after every run read, so it has the next colour.
func color_index_of_folder(folder: String) -> int:
	return _color_indices.get(folder, runs.size())


func _name_runs() -> void:
	var names := PackedStringArray()
	for run in runs:
		names.append(run.run_name)
	var shown := RunNames.shorten_all(names)
	for run in runs:
		run.short_name = shown[run.run_name]


## The run's folder as the runs folder it is in and the path below it ("user://runs/20261216_231843/behavior"); the
## whole path for a run outside every runs folder.
func display_path(run: RLRunFolder) -> String:
	for folder in roots:
		if run.path.begins_with(folder + "/"):
			return _shown(folder).path_join(run.path.substr(folder.length() + 1))
	return run.path


static func _shown(folder: String) -> String:
	var in_project := ProjectSettings.localize_path(folder)
	if in_project != folder:
		return in_project
	var user := ProjectSettings.globalize_path(USER_FOLDER).trim_suffix("/")
	return USER_FOLDER + folder.substr(user.length() + 1) if folder.begins_with(user + "/") else folder


## scene -> behavior -> Array[RLRunFolder] (newest first).
func grouped() -> Dictionary:
	var groups := {}
	for run in runs:
		var by_behavior: Dictionary = groups.get_or_add(run.scene, {})
		var list: Array = by_behavior.get_or_add(run.behavior, [])
		list.append(run)
	return groups


func of_scene(scene: String) -> Array[RLRunFolder]:
	var found: Array[RLRunFolder] = []
	for run in runs:
		if run.scene == scene:
			found.append(run)
	return found


## The run folder (holding every behavior) of the scene's newest run, or empty.
func latest_run_of(scene: String) -> String:
	var found := of_scene(scene)
	return found[0].run_path() if not found.is_empty() else ""
