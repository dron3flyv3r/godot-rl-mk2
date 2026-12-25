@tool
extends RefCounted
## A launch request run in a headless Godot process of its own (the launcher scene, the request on its command
## line; a fixed frame step, so it runs as fast as the machine allows), joined to this process by the status channel (debug_server_channel.gd). The launcher status follows
## what it reports. Its output (standard output and errors) is read into `output` instead of this process's console.
## poll() it every frame. stop() asks the game to end its training (each session writes its model and a checkpoint)
## and quit; kill() ends the process at once. Preloaded, no class_name.

const DebugServerChannel := preload("res://addons/godot_rl/editor/common/debug_server_channel.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")
const RLPipedProcess := preload("res://addons/godot_rl/editor/common/piped_process.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

signal message_received(message: RLDebugMessage)
signal ended()

## The process's main scene: it reads the request from its command line and runs it (rl_launcher.gd, training side).
const LAUNCHER_SCENE := "res://addons/godot_rl/training/Launch/rl_launcher.tscn"

var request: RLLaunchRequest
## False opens the game's window (to watch a run or play a model); true runs without one, as fast as the machine allows.
var headless := true
var channel := DebugServerChannel.new()
var status := RLLauncherStatus.new()
var pid: int:
	get:
		return _process.pid
## The Godot binary the process runs (this one by default) and the project it opens.
var executable := OS.get_executable_path()
var project := ProjectSettings.globalize_path("res://")
## What the process printed so far.
var output: RLProcessOutput:
	get:
		return _process.output
var _process: RLPipedProcess


## `process` runs the game; a test gives one of its own.
func _init(process: RLPipedProcess = null) -> void:
	_process = process if process != null else RLPipedProcess.new()
	channel.received.connect(_on_received)
	_process.ended.connect(_on_ended)


## The command line of the process for `request_`.
func arguments(request_: RLLaunchRequest) -> PackedStringArray:
	var args := PackedStringArray(["--headless"]) if headless else PackedStringArray()
	args.append_array(["--fixed-fps", str(Engine.physics_ticks_per_second), "--path", project])
	if channel.port > 0:
		args.append_array(["--remote-debug", channel.address()])
	args.append(LAUNCHER_SCENE)
	args.append("--")
	args.append_array(request_.to_args())
	return args


## Starts the process; false when it could not start.
func start(request_: RLLaunchRequest) -> bool:
	request = request_
	if channel.port == 0:
		channel.listen()
	if not _process.start(executable, arguments(request_)):
		return false
	status.started(request_)
	return true


func is_running() -> bool:
	return _process.is_running()


## How the process ended (0: well); -1 while it runs.
func exit_code() -> int:
	return _process.exit_code()


## True until poll() has reported the end of a started process. A process can end between two polls, so whoever polls goes
## on until this is false, not until is_running() is.
func needs_polling() -> bool:
	return _process.needs_polling()


func poll() -> void:
	channel.poll()
	_process.poll()


func send(command: RLDebugCommand) -> bool:
	return channel.send(command)


## Ends training gracefully: the game stops every session (models and checkpoints written) and quits.
func stop() -> bool:
	return send(RLStopCommand.new())


func kill() -> void:
	_process.kill()


func close() -> void:
	channel.close()
	_process.close()


## The last reports may have arrived while the process ended.
func _on_ended() -> void:
	channel.poll()
	status.process_ended(exit_code())
	ended.emit()


func _on_received(message: RLDebugMessage) -> void:
	status.on_message(message)
	message_received.emit(message)
