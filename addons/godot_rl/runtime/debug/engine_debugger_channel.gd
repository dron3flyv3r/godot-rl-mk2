@tool
extends "res://addons/godot_rl/runtime/debug/debug_channel.gd"
## The game's end of the status channel: Godot's remote debugger connection (EngineDebugger), present when the game
## runs from the editor or with --remote-debug. Preloaded, no class_name.


var _open := false


## Captures this channel's messages; false when no debugger is connected.
func open() -> bool:
	if _open:
		return true
	if not EngineDebugger.is_active():
		return false
	if not EngineDebugger.has_capture(PREFIX):
		EngineDebugger.register_message_capture(PREFIX, _capture)
	_open = true
	return true


func is_open() -> bool:
	return _open and EngineDebugger.is_active()


func send(message: RLDebugMessage) -> bool:
	if not is_open():
		return false
	EngineDebugger.send_message(name_of(message), message.to_wire())
	return true


func close() -> void:
	if _open and EngineDebugger.has_capture(PREFIX):
		EngineDebugger.unregister_message_capture(PREFIX)
	_open = false


## The engine strips "PREFIX:" before calling a capture.
func _capture(id: String, data: Array) -> bool:
	_deliver(StringName(id), data)
	return true
