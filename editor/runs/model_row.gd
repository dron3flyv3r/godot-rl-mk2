@tool
extends RefCounted
## One row of the Models card of a run's Overview tab: a model file the run kept (`model`), or one of its checkpoints
## (`checkpoint`, the file, and `update`, the update it was saved at), of the run as the Runs page tracks it (`entry`,
## so whether it trains is read now, not when the row was made). Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

var entry: RunEntry
## The model file; null for a checkpoint row.
var model: RunModel
## The checkpoint file; empty for a model row.
var checkpoint := ""
## The update the checkpoint was saved at; -1 for a model row.
var update := -1


static func of_model(entry_: RunEntry, model_: RunModel) -> RefCounted:
	var row := new()
	row.entry = entry_
	row.model = model_
	return row


static func of_checkpoint(entry_: RunEntry, path_: String, update_: int) -> RefCounted:
	var row := new()
	row.entry = entry_
	row.checkpoint = path_
	row.update = update_
	return row


## The run folder as it reads now.
func run() -> RunFolder:
	return entry.run


func is_checkpoint() -> bool:
	return model == null


## The file the row stands for.
func path() -> String:
	return checkpoint if is_checkpoint() else model.path
