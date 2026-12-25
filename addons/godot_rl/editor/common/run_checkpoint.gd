@tool
extends RefCounted
## A checkpoint of a run and what going on from it does: the run itself goes on from its newest one, and a long-term one,
## which is never deleted, starts a new run. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

var run: RLRunFolder
## The checkpoint file of the run's behavior.
var path := ""
## The update it was saved at.
var update := -1
## Seconds the run had trained; -1 when unknown.
var trained_seconds := -1.0
var is_long_term := false
## What a launch goes on from: the run's folder, or the long-term checkpoint's.
var launch_folder := ""


## The checkpoints the run keeps while newer ones replace them, oldest first.
static func rolling_of(run_: RLRunFolder) -> Array[RefCounted]:
	var found: Array[RefCounted] = []
	for file in run_.checkpoints():
		found.append(_of_file(run_, file, run_.run_path()))
	var saved_at: Variant = (run_.section(RLRunProgress) as RLRunProgress).checkpoint_seconds
	if not found.is_empty() and saved_at != null:
		found.back().trained_seconds = saved_at
	return found


## The long-term checkpoints that hold the run's behavior, newest first.
static func long_term_of(run_: RLRunFolder) -> Array[RefCounted]:
	var found: Array[RefCounted] = []
	for folder in run_.long_term_folders():
		var files := RLRunFolder.checkpoints_in(folder.path_join(run_.path.get_file()))
		if files.is_empty():
			continue
		var checkpoint := _of_file(run_, files[-1], folder)
		checkpoint.is_long_term = true
		checkpoint.trained_seconds = float(folder.get_file().to_int())
		found.append(checkpoint)
	return found


## Where the run can go on from: its newest checkpoint, then the long-term ones.
static func starts_of(run_: RLRunFolder) -> Array[RefCounted]:
	var found: Array[RefCounted] = []
	var rolling := rolling_of(run_)
	if not rolling.is_empty():
		found.append(rolling.back())
	found.append_array(long_term_of(run_))
	return found


static func _of_file(run_: RLRunFolder, file: String, launch_folder_: String) -> RefCounted:
	var checkpoint := new()
	checkpoint.run = run_
	checkpoint.path = file
	checkpoint.update = int(RLRunFolder.number_between(file.get_file(), RLRunFolder.CHECKPOINT_PREFIX, RLRunFolder.CHECKPOINT_EXTENSION))
	checkpoint.launch_folder = launch_folder_
	return checkpoint
