@tool
extends "res://addons/godot_rl/runtime/debug/debug_channel.gd"
## Both ends of the status channel in one process: what one end sends, the other receives, after the same wire
## round trip a real transport makes. For tools and tests that drive a game link without a debugger. Preloaded,
## no class_name.

var _other: RefCounted


## Two connected ends.
static func pair() -> Array:
	var script: Script = load("res://addons/godot_rl/runtime/debug/loopback_channel.gd")
	var a: RefCounted = script.new()
	var b: RefCounted = script.new()
	a._other = b
	b._other = a
	return [a, b]


func is_open() -> bool:
	return _other != null


func send(message: RLDebugMessage) -> bool:
	if _other == null:
		return false
	var data: Array = bytes_to_var(var_to_bytes(message.to_wire()))
	_other._deliver(message.id(), data)
	return true


func close() -> void:
	var other := _other
	_other = null
	if other != null:
		other._other = null
		other.closed.emit()
	closed.emit()
