@tool
extends RefCounted
## The runs of a scene a resume can continue: those that kept a checkpoint, newest first. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")


static func of_scene(runs: RefCounted, scene: String) -> Array[RLRunFolder]:
	var found: Array[RLRunFolder] = []
	for run in runs.of_scene(scene):
		if not run.checkpoints().is_empty():
			found.append(run)
	return found


## The newest of them (what "resume the last run" continues), or null.
static func newest_of_scene(runs: RefCounted, scene: String) -> RLRunFolder:
	var found := of_scene(runs, scene)
	return found[0] if not found.is_empty() else null
