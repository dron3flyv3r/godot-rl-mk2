@tool
extends RefCounted
## Changes on their way to a tool, the newest for each name: a dragged slider or a typed text gives many, each of which would run the
## tool again. The owner calls tick() each frame. Preloaded, no class_name.

enum RLPace {
	## Sent at once.
	NOW,
	## Sent every STEADY_SECONDS while more come: a dragged slider shows its effect on the way.
	STEADY,
	## Sent once nothing came for PAUSE_SECONDS: a half-typed name is no name.
	PAUSE,
}

const STEADY_SECONDS := 0.15
const PAUSE_SECONDS := 0.5


class RLEdit:
	var send: Callable
	var wait: float


var _edits: Dictionary[String, RLEdit] = {}


## Calls `send` when `pace` says so, instead of what waited under `name`.
func put(name: String, send: Callable, pace: RLPace) -> void:
	var edit: RLEdit = _edits.get(name)
	var is_new := edit == null
	if is_new:
		edit = RLEdit.new()
		_edits[name] = edit
	edit.send = send
	match pace:
		RLPace.NOW:
			_send(name)
		RLPace.STEADY:
			edit.wait = STEADY_SECONDS if is_new else edit.wait
		RLPace.PAUSE:
			edit.wait = PAUSE_SECONDS


func has(name: String) -> bool:
	return _edits.has(name)


func tick(delta: float) -> void:
	for name: String in _edits.keys():
		_edits[name].wait -= delta
		if _edits[name].wait <= 0.0:
			_send(name)


## Sends everything that waits.
func flush() -> void:
	for name: String in _edits.keys():
		_send(name)


func clear() -> void:
	_edits.clear()


func _send(name: String) -> void:
	var send := _edits[name].send
	_edits.erase(name)
	send.call()
