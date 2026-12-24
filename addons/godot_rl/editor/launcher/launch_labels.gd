@tool
extends RefCounted
## How the Train menu names scenes, runs and checkpoints in its detail texts. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")


## "train_discrete.tscn" for "res://samples/reach_target/train_discrete.tscn".
static func scene_name(scene: String) -> String:
	return scene.get_file()


## The update a checkpoint file holds ("update_000488.rlckpt" is update 488); -1 for another file name.
static func update_of(checkpoint: String) -> int:
	var file := checkpoint.get_file()
	if not file.begins_with(RLRunFolder.CHECKPOINT_PREFIX) or not file.ends_with(RLRunFolder.CHECKPOINT_EXTENSION):
		return -1
	var digits := file.substr(RLRunFolder.CHECKPOINT_PREFIX.length(), file.length() - RLRunFolder.CHECKPOINT_PREFIX.length() - RLRunFolder.CHECKPOINT_EXTENSION.length())
	return int(digits) if digits.is_valid_int() else -1


## "20261216_110833 · update 488": the run's folder name and where its newest checkpoint stands.
static func run_label(run: RLRunFolder) -> String:
	return "%s · update %d" % [run.run_path().get_file(), update_of(run.newest_checkpoint())]
