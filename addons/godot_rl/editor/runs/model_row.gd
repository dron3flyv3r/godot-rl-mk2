@tool
extends RefCounted
## One row of the Models card of a run's Overview tab: a model file the run kept (`model`), or one of its checkpoints
## (`checkpoint`), of the run as the Runs page tracks it (`entry`,
## so whether it trains is read now, not when the row was made). Preloaded, no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLRunCheckpoint := preload("res://addons/godot_rl/editor/common/run_checkpoint.gd")
const RLRunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

var entry: RLRunEntry
## The model file; null for a checkpoint row.
var model: RLRunModel
## The checkpoint; null for a model row.
var checkpoint: RLRunCheckpoint


static func of_model(entry_: RLRunEntry, model_: RLRunModel) -> RefCounted:
	var row := new()
	row.entry = entry_
	row.model = model_
	return row


static func of_checkpoint(entry_: RLRunEntry, checkpoint_: RLRunCheckpoint) -> RefCounted:
	var row := new()
	row.entry = entry_
	row.checkpoint = checkpoint_
	return row


## The run folder as it reads now.
func run() -> RLRunFolder:
	return entry.run


func is_checkpoint() -> bool:
	return model == null


## The file the row stands for.
func path() -> String:
	return checkpoint.path if is_checkpoint() else model.path
