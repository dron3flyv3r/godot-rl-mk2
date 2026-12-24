@tool
extends RefCounted
## The one place the editor words how a training run ended: "Finished", "Goal reached", "Stopped" (the user stopped it),
## "Failed"... per session, for a whole launch (the run bar's chip) and for a run folder (the Runs page,
## the Export dialog), where a run that died without saying so is "Interrupted". Preloaded, no class_name.

const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")

const FINISHED := "Finished"
const STOPPED := "Stopped"
const FAILED := "Failed"
## A run whose run.json says it is running but stopped writing (RLRunFolder.is_interrupted).
const INTERRUPTED := "Interrupted"

const WORDS := {
	RLSessionStatus.FinishKind.COMPLETED: FINISHED,
	RLSessionStatus.FinishKind.STOP_CONDITION: "Goal reached",
	RLSessionStatus.FinishKind.STOPPED_BY_USER: STOPPED,
	RLSessionStatus.FinishKind.FAILED: FAILED,
	RLSessionStatus.FinishKind.DIVERGED: "Diverged",
	RLSessionStatus.FinishKind.PREFLIGHT_FAILED: "Preflight failed",
}


## How a run folder's run.json says it ended, when it does not say why.
const STATUS_WORDS := {
	RLRunFolder.RLRunStatus.FINISHED: FINISHED,
	RLRunFolder.RLRunStatus.STOPPED: STOPPED,
	RLRunFolder.RLRunStatus.FAILED: FAILED,
}


## How a session ended, in a word; FINISHED for a session that has not said how.
static func of_session(session: RLSessionStatus) -> String:
	return WORDS.get(session.finish, FINISHED) if session.finish != null else FINISHED


## How a launch's run ended: the word of its sessions when they all ended the same way ("Stopped" when the user stopped
## every one, "Goal reached"), else FINISHED.
static func of_launch(launcher: RLLauncherStatus) -> String:
	if launcher.status == null or launcher.status.sessions.is_empty():
		return FINISHED
	var word := of_session(launcher.status.sessions[0])
	for session in launcher.status.sessions:
		if of_session(session) != word:
			return FINISHED
	return word


## The state of a run folder's run: "Training" while it is live, INTERRUPTED when it stopped writing, else why it ended
## as run.json records it ("Goal reached"), else its status.
static func of_run(run: RLRunFolder) -> String:
	if run.is_running():
		return ActiveWords.TRAINING if run.is_live() else INTERRUPTED
	return WORDS[run.finish_reason] if run.finish_reason != null else STATUS_WORDS[run.status]


## Whether `run` ran to its end (its budget) without another reason: its final reward is what tells it from others.
static func is_completed(run: RLRunFolder) -> bool:
	if run.is_running():
		return false
	if run.finish_reason != null:
		return run.finish_reason == RLSessionStatus.FinishKind.COMPLETED
	return run.status == RLRunFolder.RLRunStatus.FINISHED
