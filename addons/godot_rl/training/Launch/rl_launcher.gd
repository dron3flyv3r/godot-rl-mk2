class_name RLLauncher
extends Node
## Runs a scene as an RLLaunchRequest asks: from your own code with start(), or from the command line with
## rl_launcher.tscn as the scene to run.
##
## As the main scene of a process (rl_launcher.tscn, the request on the command line) it quits when the run ends: with the code the run decides when it
## does (a worker of a multi-process run: 0 stopped, 1 error, 3 refused), else 0 when it went well, 1 when a preflight found
## errors, the scene could not run or an error ended the run before anything trained. start() runs a request under any parent, in this process.

const LaunchCodes := preload("res://addons/godot_rl/runtime/launch/launch_codes.gd")
const ModelCasting := preload("res://addons/godot_rl/runtime/launch/model_casting.gd")
const SideCasting := preload("res://addons/godot_rl/runtime/launch/side_casting.gd")

## The run ended. `check` is the report of a scene check, else null.
signal ended(check: RLSceneCheckReport)

## What this launcher was asked to do.
var request: RLLaunchRequest
# docs: internal
## The game's side of the channel to the editor.
var link: RLGameLink
## The running scene, once started: its RLAcademy is it or lies below it.
var scene_root: Node
## Problems that kept the scene from running.
var problems: Array[RLDiagnostic] = []
var _quits := false


## Runs `request` under `parent`, in this process. The launcher stays in the tree after `ended`: free it yourself.
## A scene that cannot run ends inside this call, before you can connect `ended`: read `problems` after it.
##
## The channel is what links it to the editor (null: the debugger's, when connected).
static func start(request_: RLLaunchRequest, parent: Node, channel: RefCounted = null) -> RLLauncher:
	var launcher := RLLauncher.new()
	launcher.name = &"RLLauncher"
	launcher.request = request_
	launcher.link = RLGameLink.new()
	launcher.link.channel = channel
	launcher.link.launch = request_
	parent.add_child(launcher)
	return launcher


func _ready() -> void:
	if request == null:
		request = RLLaunchRequest.from_command_line()
		_quits = true
	if link == null:
		link = RLGameLink.new()
		link.launch = request
	link.run_ended.connect(_on_run_ended)
	add_child(link)
	if request == null:
		_fail(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, LaunchCodes.NO_SCENE, "", "The command line names no scene (--rl-scene=...)."))
		return
	var packed: PackedScene = load(request.scene) if ResourceLoader.exists(request.scene) else null
	if packed == null:
		_fail(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, LaunchCodes.NO_SCENE, request.scene, "The scene cannot be loaded."))
		return
	scene_root = packed.instantiate()
	var academies := _academies(scene_root)
	if academies.is_empty() and request.mode.needs_academy():
		scene_root.free()
		scene_root = null
		_fail(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, LaunchCodes.NO_ACADEMY, request.scene, "The scene has no RLAcademy to train or check it."))
		return
	if not request.model.is_empty() and not request.mode.builds_sessions() and not _cast_model():
		scene_root.free()
		scene_root = null
		return
	for academy in academies:
		request.apply_to(academy)
		academy.quit_when_done = RLAcademy.QuitWhen.NEVER
	if not request.side_players.is_empty() and not request.mode.builds_sessions():
		add_child(SideCasting.new(request.side_players))
	request.mode.prepare(scene_root, request)
	add_child(scene_root)


## The request's model plays the agents it fits; false, with the launch failed, when its file cannot be used.
func _cast_model() -> bool:
	var found: Array[RLDiagnostic] = []
	var casting := ModelCasting.of_file(request.model, found)
	if casting == null:
		var why := " ".join(found.map(func(problem: RLDiagnostic) -> String: return problem.message))
		_fail(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, LaunchCodes.MODEL_UNREADABLE, request.model, why))
		return false
	add_child(casting)
	return true


## The scene cannot run: the editor gets a failed scene check naming the problem, whatever the mode.
func _fail(problem: RLDiagnostic) -> void:
	problems.append(problem)
	RLLog.report(problem)
	var check := RLSceneCheckReport.new()
	check.scene = request.scene if request != null else ""
	check.diagnostics.append(problem)
	link.send(check)
	_finish(check)


func _on_run_ended(check: RLSceneCheckReport) -> void:
	_finish(check)


func _finish(check: RLSceneCheckReport) -> void:
	ended.emit(check)
	if not _quits:
		return
	var failed := not problems.is_empty() or (check != null and not check.passed) or _could_not_start()
	var code: Variant = _run_exit_code()
	# The debugger sends what is queued on its next poll: give it two frames.
	await get_tree().process_frame
	await get_tree().process_frame
	get_tree().quit(int(code) if code != null else (1 if failed else 0))


## The exit code a running Academy's run decided (academy_status.gd exit_code), or null.
func _run_exit_code() -> Variant:
	if scene_root == null or not is_instance_valid(scene_root):
		return null
	for academy in _academies(scene_root):
		var status: RefCounted = academy.status()
		if status != null and status.exit_code != null:
			return status.exit_code
	return null


func _could_not_start() -> bool:
	if scene_root == null or not is_instance_valid(scene_root):
		return false
	return _academies(scene_root).any(func(academy: RLAcademy) -> bool: return academy.status() != null and academy.status().could_not_start())


static func _academies(node: Node) -> Array[RLAcademy]:
	var found: Array[RLAcademy] = []
	if node is RLAcademy:
		found.append(node)
	for child in node.get_children():
		found.append_array(_academies(child))
	return found
