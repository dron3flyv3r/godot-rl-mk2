@tool
extends RefCounted
## The copies of a run's models a project keeps (an exported .rlmodel names its run and behavior in its header) and
## what uses them: the scenes and resources that depend on a copy. Walks the project's files, so call it when asked,
## not per frame. Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")

const MODEL_EXTENSION := "rlmodel"


## The .rlmodel files under `root` that a training run of this name and behavior wrote.
static func copies_of(run: RunFolder, root := "res://") -> PackedStringArray:
	var found := PackedStringArray()
	for path in _models_under(root):
		var model := RLModel.load_file(path)
		if model == null:
			continue
		var metadata := model.header.metadata
		if String(metadata.get(ModelInfo.OriginKeys.RUN, "")) == run.run_name and String(metadata.get(ModelInfo.OriginKeys.BEHAVIOR, "")) == run.behavior:
			found.append(path)
	return found


## The scenes and resources under `root` that use any copy of the run's models.
static func users_of(run: RunFolder, root := "res://") -> PackedStringArray:
	var users := PackedStringArray()
	for copy in copies_of(run, root):
		for user in ModelInfo.used_by(copy, root):
			if not users.has(user):
				users.append(user)
	return users


static func _models_under(folder: String) -> PackedStringArray:
	var found := PackedStringArray()
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() == MODEL_EXTENSION:
			found.append(folder.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		if not sub.begins_with("."):
			found.append_array(_models_under(folder.path_join(sub)))
	return found
