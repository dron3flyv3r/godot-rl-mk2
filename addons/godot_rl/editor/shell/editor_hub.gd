@tool
extends Node
## The editor's end of every running game: a game the editor plays (its debugger session's channel), a headless run
## the launcher started (a TrainingProcess) or, in tests, one end of a loopback pair. Views listen to
## message_received for typed reports and call send() for commands; launcher holds the state the run bar shows: the
## process's when the hub follows a process it started, else its own, built from what the followed game reports.
## Preloaded, no class_name.

const RLDebugChannel := preload("res://addons/godot_rl/runtime/debug/debug_channel.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")
const RLTrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")
const RLLauncherStatus := preload("res://addons/godot_rl/editor/common/launcher_status.gd")

## A report or command reply from the running game.
signal message_received(message: RLDebugMessage)
## Another game is attached, the followed game went away, or the launch changed state.
signal launch_changed()
## The process the hub started printed `text`: whole lines, each with its end.
signal process_printed(text: String)
## The process the hub started has ended, and all it printed is in output().
signal process_ended()
## A launch did not start: why, in words for the user.
signal launch_failed(reason: String)

const STILL_RUNNING := "A game of GodotRL is still running. Stop it before starting another."
const COULD_NOT_START := "The game process could not be started. Check that the Godot executable can run and that the project builds."

var channel: RLDebugChannel
var process: RLTrainingProcess
var launcher := RLLauncherStatus.new()


func _init() -> void:
	name = &"RLEditorHub"
	set_process(false)
	launcher.changed.connect(_on_launcher_changed)


## Follows `channel_` from now on (a game the editor plays, a process the hub started, or a test's loopback end). A game
## that is not the hub's process gets a launcher state of its own.
func attach(channel_: RLDebugChannel) -> void:
	if channel != null:
		channel.received.disconnect(_on_received)
		channel.closed.disconnect(_on_closed)
	channel = channel_
	if not _follows_process() and process != null and launcher == process.status:
		_use_launcher(RLLauncherStatus.new())
	if channel != null:
		channel.received.connect(_on_received)
		channel.closed.connect(_on_closed)
	launch_changed.emit()


## Starts `request` in a process of its own and follows it: without a window (`headless`), or with the game's window.
## False when it could not start.
func start(request: RLLaunchRequest, headless := true) -> bool:
	var made := RLTrainingProcess.new()
	made.headless = headless
	return run(made, request)


## Starts `request` in `process_` (a TrainingProcess set up by the caller) and follows it. False (and launch_failed)
## when a process of the hub still runs, which a new launch never closes, or when the new one could not start.
func run(process_: RLTrainingProcess, request: RLLaunchRequest) -> bool:
	if process != null and process.is_running():
		launch_failed.emit(STILL_RUNNING)
		return false
	if process != null:
		process.close()
	process = process_
	_use_launcher(process.status)
	attach(process.channel)
	if not process.start(request):
		launch_failed.emit(COULD_NOT_START)
		return false
	process.output.printed.connect(process_printed.emit)
	set_process(true)
	return true


func send(command: RLDebugCommand) -> bool:
	return channel != null and channel.send(command)


## Asks the running game to stop (training ends gracefully: models and checkpoints are written).
func stop() -> bool:
	return send(RLStopCommand.new())


## What the followed game printed, when it runs in the hub's process; null for a game the editor plays, which prints in the
## Output panel by itself.
func output() -> RLProcessOutput:
	return process.output if _follows_process() else null


func is_busy() -> bool:
	return launcher.is_busy()


func _process(_delta: float) -> void:
	if process == null:
		set_process(false)
		return
	process.poll()
	if not process.needs_polling():
		set_process(false)
		process_ended.emit()


func _exit_tree() -> void:
	if process != null:
		process.close()


func _on_received(message: RLDebugMessage) -> void:
	if not _follows_process():
		launcher.on_message(message)
	message_received.emit(message)


func _on_closed() -> void:
	if not _follows_process():
		launcher.game_ended()
	launch_changed.emit()


## True while the followed game is the process the hub started (its launcher state is the process's own).
func _follows_process() -> bool:
	return process != null and channel == process.channel


func _use_launcher(next: RLLauncherStatus) -> void:
	launcher.changed.disconnect(_on_launcher_changed)
	launcher = next
	launcher.changed.connect(_on_launcher_changed)


func _on_launcher_changed(_state: int) -> void:
	launch_changed.emit()
