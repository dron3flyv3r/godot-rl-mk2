@tool
@abstract
# docs: internal
class_name RLDebugMessage
extends RefCounted
## One message of the status channel between a running game and the editor. Its fields are its script variables
## (not starting with "_"); wire_codec.gd sends them in order, so a message declares typed fields and its id() and
## nothing else. Messages are found by id among the project's global classes (debug_messages.gd): a new message is
## one class_name script, inside the plugin or out.

const WireCodec := preload("res://addons/godot_rl/runtime/debug/wire_codec.gd")


## The message's name on the channel: snake_case, unique; an outside message starts with its owner ("lab.heatmap").
@abstract func id() -> StringName


func to_wire() -> Array:
	return WireCodec.encode(self)


## False when the data does not fit this message's fields (another version of it sent it).
func from_wire(data: Array) -> bool:
	return WireCodec.decode(self, data)
