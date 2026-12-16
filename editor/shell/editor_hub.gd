@tool
extends Node
## The editor's end of every running game: a game the editor plays (its debugger session's channel), a headless run
## the launcher started (a TrainingProcess) or, in tests, one end of a loopback pair. Views listen to
## message_received for typed reports and call send() for commands; launcher holds the state the run bar shows.
## Preloaded, no class_name.

const DebugChannel := preload("res://addons/godot_rl/runtime/debug/debug_channel.gd")
const TrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")
const LauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

## A report or command reply from the running game.
signal message_received(message: RLDebugMessage)
## Another game is attached, or the launch changed state.
signal launch_changed()

var channel: DebugChannel
var process: TrainingProcess
var launcher := LauncherStatus.new()


func _init() -> void:
	name = &"RLEditorHub"
	set_process(false)
	launcher.changed.connect(_on_launcher_changed)


## Follows `channel_` from now on (a game the editor plays, or a test's loopback end).
func attach(channel_: DebugChannel) -> void:
	if channel != null and channel.received.is_connected(_on_received):
		channel.received.disconnect(_on_received)
	channel = channel_
	if channel != null:
		channel.received.connect(_on_received)
	launch_changed.emit()


## Starts `request` in a process of its own and follows it: without a window (`headless`), or with the game's window.
## False when it could not start.
func start(request: RLLaunchRequest, headless := true) -> bool:
	if process != null:
		process.close()
	process = TrainingProcess.new()
	process.headless = headless
	launcher.changed.disconnect(_on_launcher_changed)
	launcher = process.status
	launcher.changed.connect(_on_launcher_changed)
	attach(process.channel)
	if not process.start(request):
		return false
	set_process(true)
	return true


func send(command: RLDebugCommand) -> bool:
	return channel != null and channel.send(command)


## Asks the running game to stop (training ends gracefully: models and checkpoints are written).
func stop() -> bool:
	return send(RLStopCommand.new())


func is_busy() -> bool:
	return launcher.is_busy()


func _process(_delta: float) -> void:
	if process == null:
		set_process(false)
		return
	process.poll()
	if not process.is_running():
		set_process(false)


func _exit_tree() -> void:
	if process != null:
		process.close()


func _on_received(message: RLDebugMessage) -> void:
	if process == null:
		launcher.on_message(message)
	message_received.emit(message)


func _on_launcher_changed(_state: int) -> void:
	launch_changed.emit()
