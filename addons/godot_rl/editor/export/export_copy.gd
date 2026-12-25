@tool
extends RefCounted
## The copy of a project that standard Godot exports: a folder outside the project that is kept between exports, so only
## what changed is copied and imported again. A list beside it holds what was copied; a file that is not on the list (Godot's
## imports) is never touched. Uses no nodes or resources, so sync() may run on a thread. Preloaded, no class_name.

const PROJECT := "project"
const LIST := "copied.json"

## Where the project's copy is.
var folder := ""
## The files the last sync() wrote or removed.
var changed := PackedStringArray()
var _list_path := ""
var _cancelled := false


func _init(home: String) -> void:
	folder = ProjectSettings.globalize_path(home).path_join(PROJECT)
	_list_path = home.path_join(LIST)


## The folder of the copy of the project at `root`, in the user's cache.
static func home_of(root: String) -> String:
	var path := ProjectSettings.globalize_path(root).simplify_path()
	return OS.get_cache_dir().path_join("godot_rl/export/%s" % path.md5_text())


## Makes the copy hold `contents`; the file that could not be written, or an empty string.
func sync(contents: RLExportContents) -> String:
	changed.clear()
	var before := _read_list()
	var now := {}
	var failed := ""
	for path in contents.paths():
		if _cancelled:
			break
		var stamp := _stamp(contents, path)
		if before.get(path) != stamp or not FileAccess.file_exists(on_disk(path)):
			if not _write(contents, path):
				failed = path
				break
			changed.append(path)
		now[path] = stamp
	var complete := failed.is_empty() and not _cancelled
	for path: String in before:
		if now.has(path):
			continue
		if complete:
			DirAccess.remove_absolute(on_disk(path))
			changed.append(path)
		else:
			now[path] = "" if contents.has(path) else before[path]
	_save_list(now)
	return failed


## Ends a sync() that runs on another thread after the file it is at.
func cancel() -> void:
	_cancelled = true


func on_disk(path: String) -> String:
	return folder.path_join(path.trim_prefix("res://"))


static func _stamp(contents: RLExportContents, path: String) -> String:
	if contents.is_changed(path):
		return contents.text(path).md5_text()
	var source := contents.source_of(path)
	return "%d %d" % [FileAccess.get_modified_time(source), FileAccess.get_size(source)]


func _write(contents: RLExportContents, path: String) -> bool:
	var target := on_disk(path)
	DirAccess.make_dir_recursive_absolute(target.get_base_dir())
	if contents.is_changed(path):
		var file := FileAccess.open(target, FileAccess.WRITE)
		return file != null and file.store_string(contents.text(path))
	var source := contents.source_of(path)
	if DirAccess.copy_absolute(source, target) != OK:
		return false
	if OS.get_name() != "Windows":
		FileAccess.set_unix_permissions(target, FileAccess.get_unix_permissions(source))
	return true


func _read_list() -> Dictionary:
	if not FileAccess.file_exists(_list_path):
		return {}
	var list: Variant = JSON.parse_string(FileAccess.get_file_as_string(_list_path))
	return list if list is Dictionary else {}


func _save_list(list: Dictionary) -> void:
	DirAccess.make_dir_recursive_absolute(_list_path.get_base_dir())
	var file := FileAccess.open(_list_path, FileAccess.WRITE)
	if file != null:
		file.store_string(JSON.stringify(list))
