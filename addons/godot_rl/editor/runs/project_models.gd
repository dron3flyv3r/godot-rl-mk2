@tool
extends RefCounted
## The copies of a run's models a project keeps (an exported .rlmodel names its run and behavior in its header) and
## what uses them: the scenes and resources that depend on a copy. Walks the project's files, so call it when asked,
## not per frame. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const ProjectFiles := preload("res://addons/godot_rl/editor/common/project_files.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")


## The .rlmodel files under `root` that a training run of this name and behavior wrote.
static func copies_of(run: RLRunFolder, root := "res://") -> PackedStringArray:
	var found := PackedStringArray()
	for path in ProjectFiles.ending_with(root, [RLRunFolder.MODEL_EXTENSION]):
		var model := RLModel.load_file(path)
		if model == null:
			continue
		var metadata := model.header.metadata
		if String(metadata.get(RLModelInfo.RLOriginKeys.RUN, "")) == run.run_name and String(metadata.get(RLModelInfo.RLOriginKeys.BEHAVIOR, "")) == run.behavior:
			found.append(path)
	return found


## The scenes and resources under `root` that use any copy of the run's models.
static func users_of(run: RLRunFolder, root := "res://") -> PackedStringArray:
	var copies := copies_of(run, root)
	var users := PackedStringArray()
	if copies.is_empty():
		return users
	var dependencies := RLProjectDependencies.scan(root)
	for copy in copies:
		for user in dependencies.users_of(copy):
			if not users.has(user):
				users.append(user)
	return users
