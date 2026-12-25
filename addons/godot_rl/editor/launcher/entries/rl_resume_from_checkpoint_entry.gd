@tool
class_name RLResumeFromCheckpointEntry
extends RLSceneLaunchEntry
## Resume from checkpoint…: lists the scene's runs that kept a checkpoint, each with its long-term checkpoints, and goes on
## from the one picked.

const DialogHost := preload("res://addons/godot_rl/editor/launcher/dialog_host.gd")
const CheckpointRunDialog := preload("res://addons/godot_rl/editor/launcher/checkpoint_run_dialog.gd")
const ResumableRuns := preload("res://addons/godot_rl/editor/launcher/resumable_runs.gd")
const RLRunCheckpoint := preload("res://addons/godot_rl/editor/common/run_checkpoint.gd")

const NO_RUN := "No run of this scene kept a checkpoint."


func title() -> String:
	return "Resume from checkpoint…"


func order() -> int:
	return 3


func icon_name() -> StringName:
	return &"Load"


func detail(_context: RLEditorContext) -> String:
	return "pick a run"


func disabled_reason(context: RLEditorContext) -> String:
	var reason := super.disabled_reason(context)
	if reason.is_empty() and ResumableRuns.of_scene(context.runs, context.scene_to_train()).is_empty():
		return NO_RUN
	return reason


func activate(context: RLEditorContext) -> void:
	var scene := context.scene_to_train()
	var dialog := CheckpointRunDialog.new()
	dialog.set_runs(ResumableRuns.of_scene(context.runs, scene))
	dialog.chosen.connect(func(checkpoint: RLRunCheckpoint) -> void: EditorLaunches.resume(context, scene, checkpoint.launch_folder))
	DialogHost.open(context, dialog)
