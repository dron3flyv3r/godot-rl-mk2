@tool
class_name RLResumeFromCheckpointEntry
extends RLSceneLaunchEntry
## Resume from checkpoint…: lists the scene's runs that kept a checkpoint and continues the one picked.

const LaunchRequests := preload("res://addons/godot_rl/editor/launcher/launch_requests.gd")
const DialogHost := preload("res://addons/godot_rl/editor/launcher/dialog_host.gd")
const CheckpointRunDialog := preload("res://addons/godot_rl/editor/launcher/checkpoint_run_dialog.gd")
const ResumableRuns := preload("res://addons/godot_rl/editor/launcher/resumable_runs.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")


func title() -> String:
	return "Resume from checkpoint…"


func order() -> int:
	return 3


func icon_name() -> StringName:
	return &"Load"


func detail(_context: RLEditorContext) -> String:
	return "pick a run"


func is_enabled(context: RLEditorContext) -> bool:
	return super.is_enabled(context) and not ResumableRuns.of_scene(context.runs, context.scene_to_train()).is_empty()


func activate(context: RLEditorContext) -> void:
	var scene := context.scene_to_train()
	var dialog := CheckpointRunDialog.new()
	dialog.set_runs(ResumableRuns.of_scene(context.runs, scene))
	dialog.chosen.connect(func(run: RunFolder) -> void: launch(context, LaunchRequests.resume(context, scene, run.run_path())))
	DialogHost.open(context, dialog)
