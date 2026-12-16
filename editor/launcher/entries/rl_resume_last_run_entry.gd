@tool
class_name RLResumeLastRunEntry
extends RLSceneLaunchEntry
## Resume last run: continues the newest run of the scene that kept a checkpoint, from that checkpoint.

const LaunchRequests := preload("res://addons/godot_rl/editor/launcher/launch_requests.gd")
const ResumableRuns := preload("res://addons/godot_rl/editor/launcher/resumable_runs.gd")


func title() -> String:
	return "Resume last run"


func order() -> int:
	return 2


func icon_name() -> StringName:
	return &"Reload"


func detail(context: RLEditorContext) -> String:
	var run := ResumableRuns.newest_of_scene(context.runs, context.scene_to_train())
	return LaunchLabels.run_label(run) if run != null else "no earlier run to continue"


func is_enabled(context: RLEditorContext) -> bool:
	return super.is_enabled(context) and ResumableRuns.newest_of_scene(context.runs, context.scene_to_train()) != null


func activate(context: RLEditorContext) -> void:
	var scene := context.scene_to_train()
	launch(context, LaunchRequests.resume(context, scene, ResumableRuns.newest_of_scene(context.runs, scene).run_path()))
