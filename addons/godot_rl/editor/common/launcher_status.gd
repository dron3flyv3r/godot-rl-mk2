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
## Fix: Read the error in the output of the game, fix it, and train again.
const ENDED_EARLY := &"launch.ended_early"
## Error: A training session failed; the message says why.
## Fix: Read the message and the output of the game, fix the cause, and train again.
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
## When the state became PROBLEM, in seconds of Unix time.
var problem_time := 0.0
## The exit code of the launch's process once it ended before its run did.
var exit_code := 0


func started(request_: RLLaunchRequest) -> void:
	request = request_
	hello = null
	status = null
	paused = false
	check = null
	problems.clear()
	exit_code = 0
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


## The process ended with `exit_code_`. Before it reported its end, that is a problem.
func process_ended(exit_code_ := 0) -> void:
	if state == RLLauncherState.IDLE or state == RLLauncherState.FINISHED or state == RLLauncherState.PROBLEM:
		return
	if state == RLLauncherState.PLAYING:
		_enter(RLLauncherState.IDLE)
		return
	exit_code = exit_code_
	problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, ENDED_EARLY, request.scene if request != null else "",
			"The game closed %s (exit code %s)." % [_when_it_closed(), exit_code_text(exit_code)]))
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


## The state is a problem with the launch itself, not something its scene check found.
func is_launch_problem() -> bool:
	return state == RLLauncherState.PROBLEM and (check == null or is_launch_failure(check))


## A launch crashed, could not start or its training failed, which its user has to hear. Not so a run they stopped, a game they closed (it
## exits with 0), or one that trained to its end with errors reported; and a launch that could not run its scene has sent
## its own report.
func is_news() -> bool:
	return request != null and state == RLLauncherState.PROBLEM and check == null and not was_stopped_by_user() \
			and (exit_code != 0 or has_failed() or (status != null and status.could_not_start()))


## An exit code as people look it up: a crash on Windows is a negative number, known by its hexadecimal form (0xC0000005).
static func exit_code_text(code: int) -> String:
	return str(code) if code >= 0 else "0x%08X" % (code & 0xFFFFFFFF)


## A behavior's training failed.
func has_failed() -> bool:
	return problems.any(func(problem: RLDiagnostic) -> bool: return problem.code == SESSION_FAILED)


## The game's process ended before its run did.
func ended_early() -> bool:
	return problems.any(func(problem: RLDiagnostic) -> bool: return problem.code == ENDED_EARLY)


## A behavior trained in this launch.
func has_trained() -> bool:
	return status != null and not status.sessions.is_empty()


func is_busy() -> bool:
	return state == RLLauncherState.CHECKING or state == RLLauncherState.TRAINING or state == RLLauncherState.PLAYING


func _when_it_closed() -> String:
	if state == RLLauncherState.CHECKING:
		return "before the scene check ended"
	if not has_trained():
		return "before training began"
	var updates := 0
	for session in status.sessions:
		updates = maxi(updates, (session.section(RLRunProgress) as RLRunProgress).updates)
	return "at update %d" % updates if updates > 0 else "before the first update"


func _on_status(next: RLAcademyStatus, paused_: bool) -> void:
	status = next
	paused = paused_ and not next.finished
	if request == null and state == RLLauncherState.PLAYING and not next.finished and not next.sessions.is_empty():
		_enter(RLLauncherState.TRAINING)
	if not next.finished or state == RLLauncherState.CHECKING:
		return
	# A game sends its last status more than once: each says all of its problems.
	problems.clear()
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
	exit_code = 0
	_enter(RLLauncherState.PLAYING)


func _enter(next: RLLauncherState) -> void:
	if next == state:
		return
	if next == RLLauncherState.PROBLEM and state != next:
		problem_time = Time.get_unix_time_from_system()
	state = next
	changed.emit(state)
