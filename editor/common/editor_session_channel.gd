@tool
extends "res://addons/godot_rl/runtime/debug/debug_channel.gd"
## The editor's end of the status channel to a game the editor runs (Play): one EditorDebuggerSession, fed by the
## debugger plugin (rl_debugger_plugin.gd). Preloaded, no class_name.

var session: EditorDebuggerSession


func _init(session_: EditorDebuggerSession) -> void:
	session = session_
	session.stopped.connect(closed.emit)


func is_open() -> bool:
	return session != null and session.is_active()


func send(message: RLDebugMessage) -> bool:
	if not is_open():
		return false
	session.send_message(name_of(message), message.to_wire())
	return true


## A message the plugin captured for this session; false when it is not this channel's.
func capture(name: String, data: Array) -> bool:
	var id := id_in(name)
	if id.is_empty():
		return false
	_deliver(id, data)
	return true
