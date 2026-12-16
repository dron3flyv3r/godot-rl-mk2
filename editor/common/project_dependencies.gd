@tool
extends RefCounted
## Which files of the project use which: every scene and resource file under a root, read once (scan()) into a map from
## a file to the files that depend on it. users_of() gives a file's direct users and users_closure() everything that
## reaches it through other files (a scene that instances a scene that holds a behavior that holds a model). A page
## scans when it is shown and asks as often as it likes. Preloaded, no class_name.

const FILE_EXTENSIONS := [".tscn", ".tres", ".scn", ".res"]
const DEPENDENCY_SEPARATOR := "::"
const UID_PREFIX := "uid://"

## dependency path -> PackedStringArray of the files that depend on it
var _users := {}


static func scan(root := "res://") -> RefCounted:
	var dependencies: RefCounted = load("res://addons/godot_rl/editor/common/project_dependencies.gd").new()
	dependencies._collect(root)
	return dependencies


func users_of(path: String) -> PackedStringArray:
	return _users.get(path, PackedStringArray())


## Every file that depends on `path` directly or through other files, nearest first.
func users_closure(path: String) -> PackedStringArray:
	var found := PackedStringArray()
	var seen := {path: true}
	var queue := PackedStringArray([path])
	while not queue.is_empty():
		var current := queue[0]
		queue.remove_at(0)
		for user in users_of(current):
			if not seen.has(user):
				seen[user] = true
				found.append(user)
				queue.append(user)
	return found


func is_used(path: String) -> bool:
	return _users.has(path)


func _collect(folder: String) -> void:
	if not DirAccess.dir_exists_absolute(folder):
		return
	for file in DirAccess.get_files_at(folder):
		if FILE_EXTENSIONS.any(func(extension: String) -> bool: return file.ends_with(extension)):
			var file_path := folder.path_join(file)
			for dependency in ResourceLoader.get_dependencies(file_path):
				var target := _path_of(dependency)
				var users: PackedStringArray = _users.get(target, PackedStringArray())
				users.append(file_path)
				_users[target] = users
	for sub in DirAccess.get_directories_at(folder):
		if not sub.begins_with("."):
			_collect(folder.path_join(sub))


static func _path_of(dependency: String) -> String:
	var path := dependency.get_slice(DEPENDENCY_SEPARATOR, dependency.get_slice_count(DEPENDENCY_SEPARATOR) - 1)
	if path.begins_with(UID_PREFIX):
		var id := ResourceUID.text_to_id(path)
		return ResourceUID.get_id_path(id) if ResourceUID.has_id(id) else path
	return path
