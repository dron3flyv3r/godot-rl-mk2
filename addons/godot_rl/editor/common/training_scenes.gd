@tool
extends RefCounted
## The project's training scenes: the scenes with an RLAcademy node (its script is RLAcademy or a script that extends
## it). Read from each scene's dependency list, without loading a scene; call it when asked, not per frame. Preloaded,
## no class_name.

const ProjectFiles := preload("res://addons/godot_rl/editor/common/project_files.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")

const SCENE_EXTENSIONS: PackedStringArray = [".tscn", ".scn"]
const SCRIPT_EXTENSION := ".gd"


## Paths, sorted, of the scenes under `root` that hold an Academy.
static func find(root := "res://") -> PackedStringArray:
	var academy_of := {}
	var found := PackedStringArray()
	for scene in ProjectFiles.ending_with(root, SCENE_EXTENSIONS):
		for dependency in ResourceLoader.get_dependencies(scene):
			if _is_academy_script(RLProjectDependencies.path_of(dependency), academy_of):
				found.append(scene)
				break
	return found


static func _is_academy_script(path: String, academy_of: Dictionary) -> bool:
	if not path.ends_with(SCRIPT_EXTENSION):
		return false
	if not academy_of.has(path):
		var script := load(path) as Script
		while script != null and script != RLAcademy:
			script = script.get_base_script()
		academy_of[path] = script != null
	return academy_of[path]
