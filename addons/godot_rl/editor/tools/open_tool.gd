@tool
extends RefCounted
## One open tool as the editor's views use it: the tools page, a chart and the form of a chart each hold one. It keeps what the user
## chose (saved), so the tool can be opened again as it was: after a build, on another run, after an error. The owner polls it each
## frame while on screen; off screen the tool goes on with what it does. Preloaded, no class_name.

const RLToolPort := preload("res://addons/godot_rl/editor/tools/tool_port.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")

## The tool moved: `moment` is another.
signal changed()
## `saved` is another.
signal saved_changed()
## The handle is no longer to be used (a build, the tool is closed or opened again): free, now, everything drawn with it.
signal released()

## How often a tool that waits for C# (a build, a first build) tries again.
const RETRY_SECONDS := 0.5

var tool_id: String
var subject: Dictionary
## The inputs and options as OpenToolHandle.Saved gives them; empty for a tool that was never changed.
var saved: Dictionary
## Null until the tool is open.
var handle: RefCounted
## The last moment polled; null until there is one.
var moment: RLToolMoment
## There is no tool with this id.
var is_gone := false

var _port: RLToolPort
var _edits := RLEditQueue.new()
var _is_open_wanted := true
var _retry_in := 0.0


## The tool opens at the first poll().
func _init(port: RLToolPort, tool_id_: String, subject_: Dictionary, saved_ := {}) -> void:
	_port = port
	tool_id = tool_id_
	subject = subject_
	saved = saved_
	port.unloading.connect(_on_unloading)
	port.loaded.connect(_on_loaded)


func poll(delta: float) -> void:
	if handle == null:
		_open_when_possible(delta)
	if handle == null:
		return
	_edits.tick(delta)
	var form: Dictionary = handle.call(&"Poll")
	if form.is_empty():
		return
	var before := moment
	moment = RLToolMoment.of(form)
	# While it runs only the progress moves, so what is saved cannot have changed.
	if before == null or before.phase != moment.phase or not moment.is_busy():
		_read_saved()
	changed.emit()


## Opens the tool once more, on `subject_` when it is given: other inputs, or after an error.
func reopen(subject_ := subject) -> void:
	close()
	subject = subject_
	_is_open_wanted = true
	_retry_in = 0.0


## Opens the tool once more with these inputs and options instead of its own.
func reopen_with(saved_: Dictionary) -> void:
	close()
	saved = saved_
	reopen()


## Ends the tool, also what it is doing.
func close() -> void:
	_is_open_wanted = false
	is_gone = false
	if handle == null:
		return
	_edits.flush()
	var closing := handle
	_let_go()
	closing.call(&"Close")


func set_option(option: String, value: Variant, pace := RLEditQueue.RLPace.NOW) -> void:
	_edits.put(option, _send.bind(&"SetOption", [option, value]), pace)


func choose_inputs(input: String, keys: PackedStringArray, pace := RLEditQueue.RLPace.NOW) -> void:
	_edits.put(input, _send.bind(&"ChooseInputs", [input, keys]), pace)


## Whether a change of the option or input `name` still waits to be sent, so `moment` holds an old value.
func is_waiting(name: String) -> bool:
	return _edits.has(name)


func press(action: String) -> void:
	_edits.flush()
	_send(&"Press", [action])


func cancel() -> void:
	_send(&"Cancel", [])


## Sends what waits and reads what is saved: the owner leaves the screen, so nothing polls.
func flush() -> void:
	_edits.flush()
	if handle != null:
		_read_saved()


func _open_when_possible(delta: float) -> void:
	_retry_in -= delta
	if not _is_open_wanted or _retry_in > 0.0:
		return
	_retry_in = RETRY_SECONDS
	if not _port.is_ready():
		return
	_is_open_wanted = false
	handle = _port.open(tool_id, subject, saved)
	is_gone = handle == null
	if is_gone:
		changed.emit()


func _send(method: StringName, arguments: Array) -> void:
	if handle != null:
		handle.callv(method, arguments)
		_read_saved()


func _read_saved() -> void:
	var now: Dictionary = handle.call(&"Saved")
	if now != saved:
		saved = now
		saved_changed.emit()


## Reads what is saved once more: a page of the tool's own changes options without a word, also in the middle of a run.
func _let_go() -> void:
	_read_saved()
	_edits.clear()
	moment = null
	released.emit()
	handle = null


## The bridge closes the tool itself.
func _on_unloading() -> void:
	if handle != null:
		_let_go()
		_is_open_wanted = true


func _on_loaded() -> void:
	_retry_in = 0.0
	if is_gone:
		is_gone = false
		_is_open_wanted = true


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and handle != null:
		handle.call(&"Close")
