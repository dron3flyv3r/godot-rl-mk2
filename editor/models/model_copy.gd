@tool
extends RefCounted
## Copies a model file to a path of the file system (a res:// or user:// path, or an absolute one; a relative one would
## land in the editor's working folder, which is the project), making the folders on the way. The one copy the Use Model
## and the Export plans share. Preloaded, no class_name.


## OK, or why the copy failed.
static func copy(source: String, target: String) -> Error:
	if not FileAccess.file_exists(source):
		return ERR_FILE_NOT_FOUND
	if not target.is_absolute_path():
		return ERR_INVALID_PARAMETER
	var target_on_disk := ProjectSettings.globalize_path(target)
	DirAccess.make_dir_recursive_absolute(target_on_disk.get_base_dir())
	return DirAccess.copy_absolute(ProjectSettings.globalize_path(source), target_on_disk)
