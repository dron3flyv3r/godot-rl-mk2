@tool
extends Logger
## Keeps the first script error logged while a network is traced: GDScript has no exceptions, so a script error
## (such as a traced value compared with a number) only shows here. Added with OS.add_logger for the trace's length.
## Preloaded, no class_name.

const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")

var _mutex := Mutex.new()
var _first := {}


func _log_error(function: String, file: String, line: int, code: String, rationale: String, _editor_notify: bool,
		error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
	if error_type != ERROR_TYPE_SCRIPT:
		return
	_mutex.lock()
	if _first.is_empty():
		_first = {"function": function, "file": RunnableScripts.source_file(file), "line": line, "message": rationale if rationale != "" else code}
	_mutex.unlock()


## {"function", "file", "line", "message"} of the first script error, or empty.
func first() -> Dictionary:
	_mutex.lock()
	var error := _first
	_mutex.unlock()
	return error
