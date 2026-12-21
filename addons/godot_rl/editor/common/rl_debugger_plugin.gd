@tool
extends EditorDebuggerPlugin
## Hands each debugger session of a game the editor runs its status channel (editor_session_channel.gd). The
## editor plugin adds it with add_debugger_plugin(). Preloaded, no class_name.

const DebugChannel := preload("res://addons/godot_rl/runtime/debug/debug_channel.gd")
const EditorSessionChannel := preload("res://addons/godot_rl/editor/common/editor_session_channel.gd")

## A game started (or restarted) under the editor; its messages arrive on `channel`.
signal session_started(channel: EditorSessionChannel)

var _channels := {}


func _has_capture(capture: String) -> bool:
	return capture == DebugChannel.PREFIX


func _capture(message: String, data: Array, session_id: int) -> bool:
	return _channels.has(session_id) and _channels[session_id].capture(message, data)


func _setup_session(session_id: int) -> void:
	var channel := EditorSessionChannel.new(get_session(session_id))
	_channels[session_id] = channel
	get_session(session_id).started.connect(func() -> void: session_started.emit(channel))


func channel_of(session_id: int) -> EditorSessionChannel:
	return _channels.get(session_id)
