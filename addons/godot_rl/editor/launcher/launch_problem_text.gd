@tool
extends RefCounted
## What the launch problem dialog says about a launch that ended in a problem. Preloaded, no class_name.

const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

const NOT_STARTED := "Training did not start"
const STOPPED := "Training stopped"
const ENDED_WITH_ERRORS := "Training ended with errors"
const CHECK_STOPPED := "Scene check stopped"
const LAST_CHECKPOINT := "Last checkpoint: update %d, %s. To go on from it, choose Train > Resume last run."


static func title(launcher: RLLauncherStatus) -> String:
	if launcher.request != null and launcher.request.mode.is_check():
		return CHECK_STOPPED
	if not launcher.has_trained():
		return NOT_STARTED
	return STOPPED if launcher.ended_early() or launcher.has_failed() else ENDED_WITH_ERRORS


## The run's newest checkpoint and how to go on from it; empty when it has none.
static func last_checkpoint(launcher: RLLauncherStatus) -> String:
	for session in launcher.status.sessions if launcher.status != null else []:
		var run := RLRunFolder.open(session.folder) if not session.folder.is_empty() else null
		var checkpoint: String = run.newest_checkpoint() if run != null else ""
		if not checkpoint.is_empty():
			var seconds := launcher.problem_time - FileAccess.get_modified_time(checkpoint)
			return LAST_CHECKPOINT % [LaunchLabels.update_of(checkpoint), _earlier(seconds)]
	return ""


static func _earlier(seconds: float) -> String:
	var minutes := int(seconds / 60.0)
	if minutes < 1:
		return "less than a minute earlier"
	return "1 minute earlier" if minutes == 1 else "%d minutes earlier" % minutes
