@tool
extends RefCounted
## Finds the scenes of a project whose agents have a behavior, by its name: they hold its file or a behavior of their own, or contain a
## scene that does. The scene a game would start with comes first: one no other scene contains, and rather one that plays than one that
## trains. Reads files, so call it when a dialog opens. Preloaded, no class_name.

const BehaviorFiles := preload("res://addons/godot_rl/editor/common/behavior_files.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const TrainingScenes := preload("res://addons/godot_rl/editor/common/training_scenes.gd")

const BEHAVIOR_SCRIPT := "res://addons/godot_rl/runtime/rl_behavior.gd"


static func of(behavior_name: String, root := "res://") -> PackedStringArray:
	var dependencies: RLProjectDependencies = RLProjectDependencies.scan(root)
	return _ranked(holders(behavior_name, root, dependencies), dependencies, root)


## The scenes whose agents play the model file `model`, for one that does not say what it was trained as.
static func playing(model: String, root := "res://") -> PackedStringArray:
	return _ranked(PackedStringArray([model]), RLProjectDependencies.scan(root), root)


## The scenes among `holders_` and what uses them, the one a game would start with first.
static func _ranked(holders_: PackedStringArray, dependencies: RLProjectDependencies, root: String) -> PackedStringArray:
	var found := {}
	for holder in holders_:
		for path in PackedStringArray([holder]) + dependencies.users_closure(holder):
			if _is_scene(path):
				found[path] = true
	var training := TrainingScenes.find(root)
	var rank := func(scene: String) -> int:
		return (2 if Array(dependencies.users_of(scene)).any(_is_scene) else 0) + (1 if training.has(scene) else 0)
	var scenes := found.keys()
	scenes.sort_custom(func(a: String, b: String) -> bool:
		return rank.call(a) < rank.call(b) or (rank.call(a) == rank.call(b) and a < b))
	return PackedStringArray(scenes)


## The behavior files of this name, and the scenes that hold a behavior of this name that is in no file.
static func holders(behavior_name: String, root: String, dependencies: RLProjectDependencies) -> PackedStringArray:
	var found := PackedStringArray()
	for path in BehaviorFiles.find(root):
		var behavior := load(path) as RLBehavior
		if behavior != null and behavior.get_display_name() == behavior_name:
			found.append(path)
	for path in dependencies.users_of(BEHAVIOR_SCRIPT):
		if _is_scene(path) and _has_its_own(path, behavior_name):
			found.append(path)
	return found


static func _has_its_own(scene: String, behavior_name: String) -> bool:
	var packed := load(scene) as PackedScene
	var state := packed.get_state() if packed != null else null
	for node in state.get_node_count() if state != null else 0:
		for property in state.get_node_property_count(node):
			var value: Variant = state.get_node_property_value(node, property)
			if value is RLBehavior and (value as RLBehavior).get_display_name() == behavior_name:
				return true
	return false


static func _is_scene(path: String) -> bool:
	return path.get_extension() in ["tscn", "scn"]
