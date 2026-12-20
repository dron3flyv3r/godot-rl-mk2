@tool
extends RefCounted
## Whether the game the editor follows trains a run: the session of the hub's launcher status whose folder is the run's
## and that is still active. Pause and Stop act on that game, so they ask here. Preloaded, no class_name.

const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")


## The active session of the followed game that trains `run`; null when that game trains another run or none.
static func session_of(context: RLEditorContext, run: RunFolder) -> SessionStatus:
	var launcher := context.hub.launcher
	if launcher.state != LauncherStatus.LauncherState.TRAINING or launcher.status == null:
		return null
	for session in launcher.status.sessions:
		if session.is_active() and not session.folder.is_empty() \
				and ProjectSettings.globalize_path(session.folder).simplify_path() == run.path:
			return session
	return null


## True when the followed game trains `run` now.
static func trains(context: RLEditorContext, run: RunFolder) -> bool:
	return session_of(context, run) != null


## True when the followed game trains `run` and is paused.
static func is_paused(context: RLEditorContext, run: RunFolder) -> bool:
	return trains(context, run) and context.hub.launcher.paused
