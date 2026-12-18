@tool
extends RefCounted
## One end of the status channel between a running game and the editor. Messages travel as
## [PREFIX + ":" + id, wire data]; the receiving end finds the message class by id (debug_messages.gd) and emits it
## typed. A transport extends this and calls _deliver() with what arrives. Preloaded, no class_name.

const DebugMessages := preload("res://addons/godot_rl/runtime/debug/debug_messages.gd")

const PREFIX := "godot_rl"
## Warning: The editor or game got a message no message class answers to; usually the two run different plugin versions.
## Fix: Build the C# project and restart the game, so the game and the editor run the same plugin.
const UNKNOWN_MESSAGE := &"debug.unknown_message"
## Warning: The editor got a message from the game whose data does not fit; usually the game runs another plugin
## version.
## Fix: Build the C# project and restart the game, so the game and the editor run the same plugin.
const BAD_MESSAGE := &"debug.bad_message"

signal received(message: RLDebugMessage)
## The other end went away, or this end was closed: nothing more arrives.
@warning_ignore("unused_signal")
signal closed()


## Sends a message to the other end; false when the channel cannot carry it now.
func send(_message: RLDebugMessage) -> bool:
	return false


func is_open() -> bool:
	return false


func close() -> void:
	pass


## The channel name of a message: PREFIX:id.
static func name_of(message: RLDebugMessage) -> String:
	return "%s:%s" % [PREFIX, message.id()]


## The id in a full channel name, or empty when the name is not this channel's.
static func id_in(name: String) -> StringName:
	var head := PREFIX + ":"
	return StringName(name.substr(head.length())) if name.begins_with(head) else &""


## Decodes data that arrived for `id` and emits it; an unknown id or data that does not fit is reported once.
func _deliver(id: StringName, data: Array) -> bool:
	var message := DebugMessages.create(id)
	if message == null:
		RLLog.warn_once(UNKNOWN_MESSAGE, "No message class answers the id '%s'." % id)
		return false
	if not message.from_wire(data):
		RLLog.warn_once(BAD_MESSAGE, "The data of '%s' does not fit its fields (another version sent it?)." % id)
		return false
	received.emit(message)
	return true
