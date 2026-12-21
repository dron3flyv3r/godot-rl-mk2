@tool
extends RefCounted
## Godot's remote debugger wire format on a TCP stream: every message is its length (LENGTH_BYTES) and then its Variant.
## packet_of() makes one message's bytes, to be written in one go; an instance collects the bytes read so far and hands out
## the whole messages among them, keeping a message whose bytes have not all arrived for the next read. Preloaded, no
## class_name.

const LENGTH_BYTES := 4

var _received := PackedByteArray()


## The bytes of `message`: its length, then the Variant. Written whole, a reader never sees the length without the Variant.
static func packet_of(message: Variant) -> PackedByteArray:
	var payload := var_to_bytes(message)
	var packet := PackedByteArray()
	packet.resize(LENGTH_BYTES)
	packet.encode_u32(0, payload.size())
	packet.append_array(payload)
	return packet


## Adds bytes read from the stream.
func append(bytes: PackedByteArray) -> void:
	_received.append_array(bytes)


## Every whole message received so far, in order; the bytes of a message cut short stay for the next call.
func take_messages() -> Array:
	var messages := []
	var start := 0
	while _received.size() - start >= LENGTH_BYTES:
		var length := _received.decode_u32(start)
		var end := start + LENGTH_BYTES + length
		if end > _received.size():
			break
		messages.append(bytes_to_var(_received.slice(start + LENGTH_BYTES, end)))
		start = end
	if start > 0:
		_received = _received.slice(start)
	return messages


## The bytes of a message cut short, waiting for the rest.
func pending_bytes() -> int:
	return _received.size()
