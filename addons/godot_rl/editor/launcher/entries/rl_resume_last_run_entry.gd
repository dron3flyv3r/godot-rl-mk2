@tool
class_name RLResumeLastRunEntry
extends RLSceneLaunchEntry
## Resume last run: continues the newest run of the scene that kept a checkpoint, from that checkpoint.

const ResumableRuns := preload("res://addons/godot_rl/editor/launcher/resumable_runs.gd")
const NO_RUN := "No run of this scene kept a checkpoint."


func title() -> String:
	return "Resume last run"


func order() -> int:
	return 2


func icon_name() -> StringName:
	return &"Reload"


func detail(context: RLEditorContext) -> String:
	var run := ResumableRuns.newest_of_scene(context.runs, context.scene_to_train())
	return LaunchLabels.run_label(run) if run != null else "no earlier run to continue"


func disabled_reason(context: RLEditorContext) -> String:
	var reason := super.disabled_reason(context)
	if reason.is_empty() and ResumableRuns.newest_of_scene(context.runs, context.scene_to_train()) == null:
		return NO_RUN
	return reason


func activate(context: RLEditorContext) -> void:
	var scene := context.scene_to_train()
	EditorLaunches.resume(context, scene, ResumableRuns.newest_of_scene(context.runs, scene).run_path())
