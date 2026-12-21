@tool
extends RefCounted
## The one place the editor words how a training run ended: "Finished", "Goal reached", "Stopped" (the user stopped it),
## "Failed"... per session, for a whole launch (the run bar's chip) and for a run folder (the Runs page,
## the Export dialog), where a run that died without saying so is "Interrupted". Preloaded, no class_name.

const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")

const FINISHED := "Finished"
const STOPPED := "Stopped"
const FAILED := "Failed"
## A run whose run.json says it is running but stopped writing (RunFolder.is_interrupted).
const INTERRUPTED := "Interrupted"

const WORDS := {
	SessionStatus.FinishKind.COMPLETED: FINISHED,
	SessionStatus.FinishKind.STOP_CONDITION: "Goal reached",
	SessionStatus.FinishKind.STOPPED_BY_USER: STOPPED,
	SessionStatus.FinishKind.FAILED: FAILED,
	SessionStatus.FinishKind.DIVERGED: "Diverged",
	SessionStatus.FinishKind.PREFLIGHT_FAILED: "Preflight failed",
}


## How a run folder's run.json says it ended, when it does not say why.
const STATUS_WORDS := {
	RunFolder.RunStatus.FINISHED: FINISHED,
	RunFolder.RunStatus.STOPPED: STOPPED,
	RunFolder.RunStatus.FAILED: FAILED,
}


## How a session ended, in a word; FINISHED for a session that has not said how.
static func of_session(session: SessionStatus) -> String:
	return WORDS.get(session.finish, FINISHED) if session.finish != null else FINISHED


## How a launch's run ended: the word of its sessions when they all ended the same way ("Stopped" when the user stopped
## every one, "Goal reached"), else FINISHED.
static func of_launch(launcher: LauncherStatus) -> String:
	if launcher.status == null or launcher.status.sessions.is_empty():
		return FINISHED
	var word := of_session(launcher.status.sessions[0])
	for session in launcher.status.sessions:
		if of_session(session) != word:
			return FINISHED
	return word


## The state of a run folder's run: "Training" while it is live, INTERRUPTED when it stopped writing, else why it ended
## as run.json records it ("Goal reached"), else its status.
static func of_run(run: RunFolder) -> String:
	if run.is_running():
		return ActiveWords.TRAINING if run.is_live() else INTERRUPTED
	return WORDS[run.finish_reason] if run.finish_reason != null else STATUS_WORDS[run.status]


## Whether `run` ran to its end (its budget) without another reason: its final reward is what tells it from others.
static func is_completed(run: RunFolder) -> bool:
	if run.is_running():
		return false
	if run.finish_reason != null:
		return run.finish_reason == SessionStatus.FinishKind.COMPLETED
	return run.status == RunFolder.RunStatus.FINISHED
