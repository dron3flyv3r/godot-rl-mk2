@tool
extends RefCounted
## The files of a project folder, walked from a root (folders whose name starts with a dot are skipped, as the editor
## skips them): every file whose name ends with one of some extensions, sorted. Walks the disk, so call it when a page
## is shown or a dialog opens, not per frame. Preloaded, no class_name.


## Paths of the files under `root` whose name ends with one of `suffixes` (".rlmodel", ".tres", ...), sorted.
static func ending_with(root: String, suffixes: PackedStringArray) -> PackedStringArray:
	var found := PackedStringArray()
	_collect(root, suffixes, found)
	found.sort()
	return found


static func _collect(folder: String, suffixes: PackedStringArray, found: PackedStringArray) -> void:
	if not DirAccess.dir_exists_absolute(folder):
		return
	for file in DirAccess.get_files_at(folder):
		for suffix in suffixes:
			if file.ends_with(suffix):
				found.append(folder.path_join(file))
				break
	for sub in DirAccess.get_directories_at(folder):
		if not sub.begins_with("."):
			_collect(folder.path_join(sub), suffixes, found)
