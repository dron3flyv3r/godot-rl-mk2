@tool
class_name RLExportContents
extends RefCounted
## The files an export is made from: those of the project, and what the rules (RLExportRule) change in them. It is a plan
## only: the project is read, never written. Paths are res:// paths.

const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const RLCsharpTypes := preload("res://addons/godot_rl/editor/export/csharp_types.gd")

const PROJECT_FILE := "res://project.godot"
const SCRIPT_SUFFIX := ".gd"
const PLUGIN := "res://addons/godot_rl/"
const IGNORE_FILE := ".gdignore"
## Godot's Android build template: ignored by the editor, needed by an export.
const ANDROID := "res://android"
## Files that can name a folder the editor ignores (a library, an HTML shell).
const NAMING_SUFFIXES: PackedStringArray = [".gdextension", ".cfg", ".godot"]

## The folder of the project: res://, or another project's in a test.
var root := "res://"
var preset: RLExportPreset
## The project's own files, as they were found.
var sources := PackedStringArray()
## The C# scripts among them, by what they are.
var csharp: RLCsharpTypes
## res:// path -> true for a file that is copied as it is, or its new text.
var _files := {}
## The files a preset that exports only chosen ones takes along: path -> true. Read when first asked for.
var _chosen := {}


static func read(root_: String, preset_: RLExportPreset) -> RLExportContents:
	var contents := RLExportContents.new()
	contents.root = root_
	contents.preset = preset_
	contents._collect("res://", false)
	contents._collect_named_folders()
	contents.sources.sort()
	contents.csharp = RLCsharpTypes.new(contents.sources)
	return contents


## Every file of the game, sorted.
func paths() -> PackedStringArray:
	var all := PackedStringArray(_files.keys())
	all.sort()
	return all


## The project's own files (none of the plugin's) that are part of the exported game and whose name ends with one of `suffixes`.
func game_files(suffixes: PackedStringArray) -> PackedStringArray:
	var found := PackedStringArray()
	for path in paths():
		if not path.begins_with(PLUGIN) and Array(suffixes).any(path.ends_with) and _is_exported(path):
			found.append(path)
	return found


## Scripts are in every export: RLPresetRule adds them to a preset of chosen files.
func _is_exported(path: String) -> bool:
	if preset.excludes(path):
		return false
	return not preset.exports_chosen() or path.ends_with(SCRIPT_SUFFIX) or preset.includes(path) or _chosen_files().has(path)


func _chosen_files() -> Dictionary:
	if _chosen.is_empty():
		var queue := preset.export_files + _autoloads()
		while not queue.is_empty():
			var path := queue[queue.size() - 1]
			queue.remove_at(queue.size() - 1)
			if _chosen.has(path) or not has(path):
				continue
			_chosen[path] = true
			for dependency in ResourceLoader.get_dependencies(source_of(path)):
				queue.append(ProjectDependencies.path_of(dependency))
	return _chosen


## Godot exports the autoloads with every preset.
func _autoloads() -> PackedStringArray:
	var file := ConfigFile.new()
	var found := PackedStringArray()
	if file.parse(text(PROJECT_FILE)) == OK and file.has_section("autoload"):
		for name in file.get_section_keys("autoload"):
			found.append(ProjectDependencies.path_of(String(file.get_value("autoload", name)).trim_prefix("*")))
	return found


func has(path: String) -> bool:
	return _files.has(path)


## The text of `path` as the export gets it; empty when it is not there.
func text(path: String) -> String:
	if is_changed(path):
		return _files[path]
	return FileAccess.get_file_as_string(source_of(path)) if has(path) else ""


## Gives `path` a new text in the export, or adds it.
func set_text(path: String, text_: String) -> void:
	_files[path] = text_


## Leaves `path` out of the export.
func remove(path: String) -> void:
	_files.erase(path)


## True when the export gets another text than the project's file.
func is_changed(path: String) -> bool:
	return _files.get(path) is String


## Where the project keeps `path` on disk.
func source_of(path: String) -> String:
	return root.path_join(path.trim_prefix("res://"))


## Adds the files of `folder`. `complete`: also hidden files and ignored folders.
func _collect(folder: String, complete: bool) -> void:
	var directory := DirAccess.open(source_of(folder))
	if directory == null:
		return
	directory.include_hidden = complete
	for file in directory.get_files():
		_add(folder.path_join(file))
	for sub in directory.get_directories():
		var path := folder.path_join(sub)
		if complete or path == ANDROID or not _is_ignored(path):
			_collect(path, complete or path == ANDROID)


func _add(path: String) -> void:
	if not _files.has(path):
		_files[path] = true
		sources.append(path)


func _is_ignored(folder: String) -> bool:
	return FileAccess.file_exists(source_of(folder).path_join(IGNORE_FILE))


## The editor ignores a folder with a .gdignore file, yet an export can need one: a library named by a .gdextension file, an
## HTML shell or an icon named by a preset.
func _collect_named_folders() -> void:
	var naming := PackedStringArray()
	for path in sources:
		if Array(NAMING_SUFFIXES).any(path.ends_with):
			naming.append(path)
	for path in naming:
		var folder := path.get_base_dir()
		for quoted in RegEx.create_from_string("\"([^\"\\n]+/[^\"\\n]*)\"").search_all(text(path)):
			var named := quoted.get_string(1)
			if not named.begins_with("res://"):
				named = folder.path_join(named).simplify_path()
			var ignored := _ignored_folder_of(named)
			if not ignored.is_empty():
				_collect(ignored, true)


## The outermost ignored folder that holds the file `path`; empty when none does or there is no such file.
func _ignored_folder_of(path: String) -> String:
	if not FileAccess.file_exists(source_of(path)) and not DirAccess.dir_exists_absolute(source_of(path)):
		return ""
	var folder := "res://"
	for part in path.get_base_dir().trim_prefix("res://").split("/", false):
		folder = folder.path_join(part)
		if _is_ignored(folder):
			return folder
	return ""
