@tool
extends RefCounted
## A launch request run in a headless Godot process of its own (the launcher scene, the request on its command
## line; a fixed frame step, so it runs as fast as the machine allows), joined to this process by the status channel (debug_server_channel.gd). The launcher status follows
## what it reports. Its output (standard output and errors) is read into `output` instead of this process's console.
## poll() it every frame. stop() asks the game to end its training (each session writes its model and a checkpoint)
## and quit; kill() ends the process at once. Preloaded, no class_name.

const DebugServerChannel := preload("res://addons/godot_rl/editor/common/debug_server_channel.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

signal message_received(message: RLDebugMessage)
signal ended()

## The process's main scene: it reads the request from its command line and runs it (rl_launcher.gd, training side).
const LAUNCHER_SCENE := "res://addons/godot_rl/training/Launch/rl_launcher.tscn"
const READ_CHUNK := 65536

var request: RLLaunchRequest
## False opens the game's window (to watch a run or play a model); true runs without one, as fast as the machine allows.
var headless := true
var channel := DebugServerChannel.new()
var status := RLLauncherStatus.new()
var pid := -1
## The Godot binary the process runs (this one by default) and the project it opens.
var executable := OS.get_executable_path()
var project := ProjectSettings.globalize_path("res://")
## What the process printed so far.
var output := RLProcessOutput.new()
var _pipes: Array[FileAccess] = []
var _ended := false


func _init() -> void:
	channel.received.connect(_on_received)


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
	_ended = false
	if channel.port == 0:
		channel.listen()
	output = RLProcessOutput.new()
	var started := OS.execute_with_pipe(executable, arguments(request_), false)
	if started.is_empty():
		pid = -1
		return false
	pid = started["pid"]
	_pipes = [started["stdio"], started["stderr"]]
	status.started(request_)
	return true


func is_running() -> bool:
	return pid > 0 and OS.is_process_running(pid)


## How the process ended (0: well); -1 while it runs.
func exit_code() -> int:
	return OS.get_process_exit_code(pid)


## True until poll() has reported the end of a started process. A process can end between two polls, so whoever polls goes
## on until this is false, not until is_running() is.
func needs_polling() -> bool:
	return pid > 0 and not _ended


func poll() -> void:
	channel.poll()
	_read_output()
	if needs_polling() and not is_running():
		_ended = true
		channel.poll()
		_read_output()
		output.finish()
		status.process_ended(exit_code())
		ended.emit()


func send(command: RLDebugCommand) -> bool:
	return channel.send(command)


## Ends training gracefully: the game stops every session (models and checkpoints written) and quits.
func stop() -> bool:
	return send(RLStopCommand.new())


func kill() -> void:
	if is_running():
		OS.kill(pid)


func close() -> void:
	channel.close()
	for pipe in _pipes:
		pipe.close()
	_pipes.clear()


## Reads what the pipes hold now; a process whose output nobody reads would stop when the pipe is full.
func _read_output() -> void:
	for source in _pipes.size():
		var bytes := _pipes[source].get_buffer(READ_CHUNK)
		while not bytes.is_empty():
			output.add(source, bytes)
			bytes = _pipes[source].get_buffer(READ_CHUNK)


func _on_received(message: RLDebugMessage) -> void:
	status.on_message(message)
	message_received.emit(message)
