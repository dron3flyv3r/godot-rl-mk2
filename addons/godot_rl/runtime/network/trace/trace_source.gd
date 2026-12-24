@tool
extends RefCounted
## Where a network script's calls come from, read from the GDScript stack. Used only while a network is traced (once,
## before training), never per step. Ops are named by the stack too, so a build that tracks no call stacks (a release
## export without debug/settings/gdscript/always_track_call_stacks) cannot trace a network: tracks_calls() says so
## before a trace starts. Preloaded, no class_name.

const RLKeys := preload("res://addons/godot_rl/runtime/network/network_contract.gd").RLKeys
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")

## The network API's own scripts: a place is the first frame outside them.
const API_FOLDER := "res://addons/godot_rl/runtime/network/"
## The tracer's entry (RLNetwork): a module made below it, by a parent's _build() during the trace, takes its parent's place.
const TRACE_ENTRY := &"_rl_network_trace"
## The method whose module is an op's scope (C#: SymbolModule.Forward); a helper method it calls records in it too.
const SCOPE_METHOD := &"forward"
const PATH_MEMBER := "_rl_path"
const RECORDER_MEMBER := "_rl_recorder"
## In op_site's answer: the scope's module is no module of the trace (made outside _build(), or not kept in a variable).
const NOT_A_FIELD := "not_a_field"

static var _untracked := false


## Whether this build tracks call stacks, which naming ops needs.
static func tracks_calls() -> bool:
	return not _untracked and not get_stack().is_empty()


## Calls `body` as a build that tracks no call stacks would (a release export), and returns what it returns.
static func as_untracked(body: Callable) -> Variant:
	_untracked = true
	var result: Variant = body.call()
	_untracked = false
	return result


## {"file", "line"} of the line that is making a layer or module; empty when the tracer itself makes it.
static func caller() -> Dictionary:
	for frame: Dictionary in get_stack():
		var file: String = frame["source"]
		if not file.begins_with(API_FOLDER):
			return {RLKeys.FILE: RunnableScripts.source_file(file), RLKeys.LINE: frame["line"]}
		if frame["function"] == TRACE_ENTRY:
			return {}
	return {}


## Where an op is being recorded: "path", the module of `recorder`'s trace whose forward() runs (the innermost one;
## "" for the network itself), "file"/"line" of the first frame outside the network API, and NOT_A_FIELD when that
## forward() is a module's the trace did not find.
static func op_site(recorder: Object) -> Dictionary:
	var site := {RLKeys.PATH: ""}
	var scoped := false
	for backtrace in Engine.capture_script_backtraces(true):
		for frame in backtrace.get_frame_count():
			if not site.has(RLKeys.FILE) and not backtrace.get_frame_file(frame).begins_with(API_FOLDER):
				site[RLKeys.FILE] = RunnableScripts.source_file(backtrace.get_frame_file(frame))
				site[RLKeys.LINE] = backtrace.get_frame_line(frame)
			if not scoped and backtrace.get_frame_function(frame) == SCOPE_METHOD:
				scoped = _scope(backtrace, frame, recorder, site)
			if scoped and site.has(RLKeys.FILE):
				return site
	return site


## Puts the frame's module path into `site` when the frame runs a module's (or the network's) forward(); whether it does.
static func _scope(backtrace: ScriptBacktrace, frame: int, recorder: Object, site: Dictionary) -> bool:
	var path: Variant = null
	var ours := false
	for member in backtrace.get_member_variable_count(frame):
		match backtrace.get_member_variable_name(frame, member):
			PATH_MEMBER:
				path = backtrace.get_member_variable_value(frame, member)
			RECORDER_MEMBER:
				ours = is_same(backtrace.get_member_variable_value(frame, member), recorder)
	if path == null:
		return false
	if ours:
		site[RLKeys.PATH] = path
	else:
		site[NOT_A_FIELD] = true
	return true
