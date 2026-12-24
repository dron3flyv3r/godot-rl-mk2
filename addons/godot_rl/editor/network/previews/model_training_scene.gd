@tool
extends RefCounted
## The scene a model was trained in (the origin_scene its run wrote into it), read for the algorithm that trained it. A
## model file holds the actor's stream only and names no algorithm, so where the edited scene has no Academy the network
## card takes the heads from the scene the model names, as that scene is saved now: most likely the heads it trained.
## Preloaded, no class_name.

const RLModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const AlgorithmInForce := preload("res://addons/godot_rl/editor/network/previews/algorithm_in_force.gd")


## The path of the scene `model` was trained in; empty when it names none.
static func path_of(model: RLModel) -> String:
	if model == null or model.header == null:
		return ""
	return String(model.header.metadata.get(RLModelInfo.RLOriginKeys.SCENE, ""))


## The algorithm the scene at `path` trains `behavior` with, as a run there picks it; null when the file is gone or the
## scene has no algorithm for it.
static func algorithm_of(path: String, behavior: RLBehavior) -> Resource:
	if path.is_empty() or not ResourceLoader.exists(path, "PackedScene"):
		return null
	var scene := load(path) as PackedScene
	if scene == null:
		return null
	var root := scene.instantiate(PackedScene.GEN_EDIT_STATE_DISABLED)
	if root == null:
		return null
	var algorithm := AlgorithmInForce.below(behavior, root, EditedScene.academy(root))
	root.free()
	return algorithm
