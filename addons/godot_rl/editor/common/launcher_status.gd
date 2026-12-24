@tool
extends RefCounted
## What the launcher shows: whether it is idle, checking a scene, training or playing, finished, or stopped by a
## problem, built from what the game reports (hello, training status, scene check) and whether its process still
## runs. A game nobody launched (one the editor plays) is playing from its hello on, training from its first training
## status, and idle again when it ends. Preloaded, no class_name.

const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
const RLSessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")

enum RLLauncherState { IDLE, CHECKING, TRAINING, PLAYING, FINISHED, PROBLEM }

## Error: The training process ended before the run reported its end, usually because the game crashed or was closed.
## Fix: Read the process output (the Output panel) for the error that stopped it, fix it, and train again.
const ENDED_EARLY := &"launch.ended_early"
## Error: A training session failed; the message says why.
## Fix: Read the message and the Output panel of the training process, fix the cause, and train again.
const SESSION_FAILED := &"session.failed"

signal changed(state: RLLauncherState)

var state: RLLauncherState = RLLauncherState.IDLE
var request: RLLaunchRequest
var hello: RLHelloReport
## The newest training status, or null.
var status: RLAcademyStatus
## Whether the game is paused, as its last training report said.
var paused := false
## The scene check of the last preflight (or of a launch that could not run), or null.
var check: RLSceneCheckReport
## Why the state is PROBLEM.
var problems: Array[RLDiagnostic] = []


func started(request_: RLLaunchRequest) -> void:
	request = request_
	hello = null
	status = null
	paused = false
	check = null
	problems.clear()
	_enter(state_of(request.mode))


func on_message(message: RLDebugMessage) -> void:
	if message is RLHelloReport:
		if request == null and not message.launched:
			_played(message)
		hello = message
	elif message is RLTrainingStatusReport:
		_on_status(message.status, message.paused)
	elif message is RLSceneCheckReport:
		_on_check(message)


## The process ended. Before it reported its end, that is a problem.
func process_ended() -> void:
	if state == RLLauncherState.IDLE or state == RLLauncherState.FINISHED or state == RLLauncherState.PROBLEM:
		return
	if state == RLLauncherState.PLAYING:
		_enter(RLLauncherState.IDLE)
		return
	problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, ENDED_EARLY, request.scene if request != null else "",
			"The process ended before the run reported its end; see its output."))
	_enter(RLLauncherState.PROBLEM)


## A game nobody launched ended (the editor stopped playing it): idle again, unless it reported its end.
func game_ended() -> void:
	if request == null and is_busy():
		_enter(RLLauncherState.IDLE)


## The busy state a launch in `mode` shows: what the mode does, not which mode it is.
static func state_of(mode: RLLaunchMode) -> RLLauncherState:
	if mode.is_check():
		return RLLauncherState.CHECKING
	return RLLauncherState.TRAINING if mode.builds_sessions() else RLLauncherState.PLAYING


## The run ended because the user stopped it (every session of the status was stopped by the user).
func was_stopped_by_user() -> bool:
	if status == null or status.sessions.is_empty():
		return false
	for session in status.sessions:
		if session.finish != RLSessionStatus.FinishKind.STOPPED_BY_USER:
			return false
	return true


## True when `report` is the report of a launch that could not run its scene (the launcher sends a scene check report
## naming the problem, whatever the mode); a launch of a check mode reports the check itself, and so does a game nobody
## launched.
func is_launch_failure(report: RLSceneCheckReport) -> bool:
	return request != null and not request.mode.is_check() and not report.diagnostics.is_empty()


func is_busy() -> bool:
	return state == RLLauncherState.CHECKING or state == RLLauncherState.TRAINING or state == RLLauncherState.PLAYING


func _on_status(next: RLAcademyStatus, paused_: bool) -> void:
	status = next
	paused = paused_ and not next.finished
	if request == null and state == RLLauncherState.PLAYING and not next.finished and not next.sessions.is_empty():
		_enter(RLLauncherState.TRAINING)
	if not next.finished or state == RLLauncherState.CHECKING:
		return
	for session in next.sessions:
		if session.state == RLSessionStatus.RLSessionState.FAILED or session.finish in [RLSessionStatus.FinishKind.FAILED, RLSessionStatus.FinishKind.DIVERGED]:
			problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, SESSION_FAILED, session.behavior, session.finish_detail))
	problems.append_array(next.diagnostics.filter(func(d: RLDiagnostic) -> bool: return d.severity == RLDiagnostic.RLSeverity.ERROR))
	_enter(RLLauncherState.PROBLEM if not problems.is_empty() else RLLauncherState.FINISHED)


func _on_check(report: RLSceneCheckReport) -> void:
	check = report
	if report.passed:
		_enter(RLLauncherState.FINISHED)
		return
	problems.append_array(report.diagnostics.filter(func(d: RLDiagnostic) -> bool: return d.severity == RLDiagnostic.RLSeverity.ERROR))
	_enter(RLLauncherState.PROBLEM)


func _played(hello_: RLHelloReport) -> void:
	hello = hello_
	status = null
	paused = false
	check = null
	problems.clear()
	_enter(RLLauncherState.PLAYING)


func _enter(next: RLLauncherState) -> void:
	if next == state:
		return
	state = next
	changed.emit(state)
