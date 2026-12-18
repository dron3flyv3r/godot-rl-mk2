@tool
extends RefCounted
## A training run as its Academy reports it: the launch mode's id (RLLaunchMode.id()), physics ticks so far, whether
## every session ended, the engine speed, the run folder (empty when nothing is written), one SessionStatus per
## behavior, the problems the run found and the process's exit code when the run decides it. read(academy) asks the C# engine (METHOD) and reads its dictionary
## (Keys, DiagnosticKeys). Preloaded, no class_name.

const SessionStatus := preload("res://addons/godot_rl/runtime/training/session_status.gd")
const AcademyContract := preload("res://addons/godot_rl/runtime/training/academy_contract.gd")

## The engine method that returns the status dictionary.
const METHOD := &"Status"


class Keys:
	const MODE := &"mode"
	const TICKS := &"ticks"
	const PREFLIGHT_TICKS := &"preflight_ticks"
	const FINISHED := &"finished"
	const TIME_SCALE := &"time_scale"
	const RUN_FOLDER := &"run_folder"
	const SESSIONS := &"sessions"
	const DIAGNOSTICS := &"diagnostics"
	const EXIT_CODE := &"exit_code"


class DiagnosticKeys:
	const SEVERITY := &"severity"
	const CODE := &"code"
	const PATH := &"path"
	const MESSAGE := &"message"


var mode := &""
var ticks := 0
## The scene check's length in ticks, or null when the run is not a check.
var preflight_ticks: Variant = null
var finished := false
var time_scale := 1.0
var run_folder := ""
var sessions: Array[SessionStatus] = []
var diagnostics: Array[RLDiagnostic] = []
## The code the process exits with when its run decides it (a worker of a multi-process run); null otherwise.
var exit_code: Variant = null


## The Academy's status; null without its engine (no .NET).
static func read(academy: RLAcademy) -> RefCounted:
	var engine := academy.engine()
	if engine == null:
		return null
	return from_dict(engine.call(METHOD))


static func from_dict(data: Dictionary) -> RefCounted:
	var status: RefCounted = load("res://addons/godot_rl/runtime/training/academy_status.gd").new()
	status.mode = StringName(data.get(Keys.MODE, &""))
	status.ticks = int(data.get(Keys.TICKS, 0))
	status.preflight_ticks = data.get(Keys.PREFLIGHT_TICKS)
	status.finished = bool(data.get(Keys.FINISHED, false))
	status.time_scale = float(data.get(Keys.TIME_SCALE, 1.0))
	status.run_folder = String(data.get(Keys.RUN_FOLDER, ""))
	for session in data.get(Keys.SESSIONS, []):
		status.sessions.append(SessionStatus.from_dict(session))
	for problem in data.get(Keys.DIAGNOSTICS, []):
		status.diagnostics.append(diagnostic_from_dict(problem))
	if data.has(Keys.EXIT_CODE):
		status.exit_code = int(data[Keys.EXIT_CODE])
	return status


static func diagnostic_from_dict(data: Dictionary) -> RLDiagnostic:
	return RLDiagnostic.make(int(data.get(DiagnosticKeys.SEVERITY, RLDiagnostic.Severity.ERROR)),
			StringName(data.get(DiagnosticKeys.CODE, &"")), String(data.get(DiagnosticKeys.PATH, "")),
			String(data.get(DiagnosticKeys.MESSAGE, "")))


func session_of(behavior: String) -> SessionStatus:
	for session in sessions:
		if session.behavior == behavior:
			return session
	return null


func error_count() -> int:
	var count := 0
	for diagnostic in diagnostics:
		if diagnostic.severity == RLDiagnostic.Severity.ERROR:
			count += 1
	return count
