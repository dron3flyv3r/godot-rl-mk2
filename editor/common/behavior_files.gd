@tool
extends RefCounted
## The RLBehavior resource files of a project (text .tres files whose header names the RLBehavior script class), found
## by reading each file's first line. Preloaded, no class_name.

const BEHAVIOR_HEADER := 'script_class="RLBehavior"'


## Paths, sorted, of the behavior files under `root`.
static func find(root := "res://") -> PackedStringArray:
	var found := PackedStringArray()
	_collect(root, found)
	found.sort()
	return found


static func _collect(folder: String, found: PackedStringArray) -> void:
	if not DirAccess.dir_exists_absolute(folder):
		return
	for file in DirAccess.get_files_at(folder):
		if file.ends_with(".tres") and _is_behavior(folder.path_join(file)):
			found.append(folder.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		if not sub.begins_with("."):
			_collect(folder.path_join(sub), found)


static func _is_behavior(path: String) -> bool:
	var file := FileAccess.open(path, FileAccess.READ)
	return file != null and file.get_line().contains(BEHAVIOR_HEADER)
