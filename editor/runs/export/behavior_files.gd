@tool
extends RefCounted
## The behavior resources (RLBehavior .tres files) a project keeps, found by the script class a resource file names in
## its first line, so no scene or resource is loaded to find them; and the change "use this model": set it on a
## behavior and switch the behavior to inference. Preloaded, no class_name.

const SCRIPT_CLASS_MARK := "script_class=\"RLBehavior\""
const RESOURCE_EXTENSION := "tres"


## The .tres files under `root` that hold an RLBehavior called `behavior_name` (its name, or its file name when it has none).
static func named(behavior_name: String, root := "res://") -> PackedStringArray:
	var found := PackedStringArray()
	for path in _behavior_files(root):
		var behavior := load(path) as RLBehavior
		if behavior != null and behavior.get_display_name() == behavior_name:
			found.append(path)
	return found


## Sets the model of the behavior file and switches it to inference; false when it could not be saved.
static func use_model(behavior_path: String, model: Resource) -> bool:
	var behavior := load(behavior_path) as RLBehavior
	if behavior == null:
		return false
	behavior.model = model as RLModel
	behavior.mode = RLBehavior.BehaviorMode.INFERENCE
	return ResourceSaver.save(behavior, behavior_path) == OK


static func _behavior_files(folder: String) -> PackedStringArray:
	var found := PackedStringArray()
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() == RESOURCE_EXTENSION and _names_behavior_class(folder.path_join(file)):
			found.append(folder.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		if not sub.begins_with("."):
			found.append_array(_behavior_files(folder.path_join(sub)))
	return found


static func _names_behavior_class(path: String) -> bool:
	var file := FileAccess.open(path, FileAccess.READ)
	return file != null and file.get_line().contains(SCRIPT_CLASS_MARK)
