@tool
extends RefCounted
## A process of its own whose output (standard output and errors) is read into `output` instead of this process's
## console. poll() it every frame until needs_polling() is false. Preloaded, no class_name.

const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")

## The process has ended and all it printed is in `output`.
signal ended()

const READ_CHUNK := 65536

var pid := -1
## What the process printed so far.
var output := RLProcessOutput.new()
var _pipes: Array[FileAccess] = []
var _ended := false


## Starts `executable` with `arguments`; false when it could not start.
func start(executable: String, arguments: PackedStringArray) -> bool:
	close()
	_ended = false
	output = RLProcessOutput.new()
	var started := OS.execute_with_pipe(executable, arguments, false)
	if started.is_empty():
		pid = -1
		return false
	pid = started["pid"]
	_pipes = [started["stdio"], started["stderr"]]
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
	_read_output()
	if needs_polling() and not is_running():
		_ended = true
		_read_output()
		output.finish()
		ended.emit()


func kill() -> void:
	if is_running():
		OS.kill(pid)


func close() -> void:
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
