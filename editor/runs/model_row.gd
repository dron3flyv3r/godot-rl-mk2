@tool
extends RefCounted
## One row of the Models card of a run's Overview tab: a model file the run kept (`model`), or one of its checkpoints
## (`checkpoint`, the file, and `update`, the update it was saved at). Preloaded, no class_name.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

var run: RunFolder
## The model file; null for a checkpoint row.
var model: RunModel
## The checkpoint file; empty for a model row.
var checkpoint := ""
## The update the checkpoint was saved at; -1 for a model row.
var update := -1


static func of_model(run_: RunFolder, model_: RunModel) -> RefCounted:
	var row := new()
	row.run = run_
	row.model = model_
	return row


static func of_checkpoint(run_: RunFolder, path: String, update_: int) -> RefCounted:
	var row := new()
	row.run = run_
	row.checkpoint = path
	row.update = update_
	return row


func is_checkpoint() -> bool:
	return model == null
