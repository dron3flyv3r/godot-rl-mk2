@tool
extends RefCounted
## Where a network script's calls come from, read from the GDScript stack. Used only while a network is traced (once,
## before training), never per step. Where the stack is not available (a release export) every place is unknown and
## ops sit in the network's own scope. Preloaded, no class_name.

## The network API's own scripts: a place is the first frame outside them.
const API_FOLDER := "res://addons/godot_rl/runtime/network/"
## The tracer's entry (RLNetwork): a module made below it, by a parent's _build() during the trace, takes its parent's place.
const TRACE_ENTRY := &"_rl_network_trace"
const PATH_MEMBER := "_rl_path"
const RECORDER_MEMBER := "_rl_recorder"


## {"file", "line"} of the line that is making a layer or module; empty when the tracer itself makes it.
static func caller() -> Dictionary:
	for frame: Dictionary in get_stack():
		var file: String = frame["source"]
		if not file.begins_with(API_FOLDER):
			return {"file": file, "line": frame["line"]}
		if frame["function"] == TRACE_ENTRY:
			return {}
	return {}


## Where an op is being recorded: "path", the module of `recorder`'s trace whose code runs (the innermost such frame;
## "" for the network itself), and "file"/"line" of the first frame outside the network API.
static func op_site(recorder: Object) -> Dictionary:
	var site := {"path": ""}
	var scoped := false
	for backtrace in Engine.capture_script_backtraces(true):
		for frame in backtrace.get_frame_count():
			if not site.has("file") and not backtrace.get_frame_file(frame).begins_with(API_FOLDER):
				site["file"] = backtrace.get_frame_file(frame)
				site["line"] = backtrace.get_frame_line(frame)
			if not scoped:
				var path: Variant = _module_path(backtrace, frame, recorder)
				if path != null:
					site["path"] = path
					scoped = true
			if scoped and site.has("file"):
				return site
	return site


## The path of the frame's object when it is a module (or the network) of `recorder`'s trace, else null.
static func _module_path(backtrace: ScriptBacktrace, frame: int, recorder: Object) -> Variant:
	var path: Variant = null
	var ours := false
	for member in backtrace.get_member_variable_count(frame):
		match backtrace.get_member_variable_name(frame, member):
			PATH_MEMBER:
				path = backtrace.get_member_variable_value(frame, member)
			RECORDER_MEMBER:
				ours = is_same(backtrace.get_member_variable_value(frame, member), recorder)
	return path if ours else null
