@tool
extends "res://addons/godot_rl/runtime/debug/debug_channel.gd"
## The editor's end of the status channel to a game it started itself (a headless training process): a remote
## debugger server on a local port the game joins with --remote-debug. It speaks Godot's remote debugger protocol
## (each message a [name, thread, data] Variant) and lets a game that stops at a script error continue, so a
## training process never waits for a debugger nobody watches. poll() it every frame. Preloaded, no class_name.

const DebugPackets := preload("res://addons/godot_rl/editor/common/debug_packets.gd")

const HOST := "127.0.0.1"
const FIRST_PORT := 6100
const PORTS := 200
## Remote debugger messages this channel answers on its own.
const DEBUG_ENTER := "debug_enter"
const CONTINUE := "continue"

signal connected()
signal disconnected()

var port := 0
var _server := TCPServer.new()
var _peer: StreamPeerTCP
var _thread := 1
var _packets := DebugPackets.new()


## Listens on the first free port from FIRST_PORT; returns it, or 0 when none was free.
func listen() -> int:
	var start := FIRST_PORT + randi() % PORTS
	for i in PORTS:
		var candidate := FIRST_PORT + (start - FIRST_PORT + i) % PORTS
		if _server.listen(candidate, HOST) == OK:
			port = candidate
			return port
	return 0


## The address to give the game: --remote-debug <address>.
func address() -> String:
	return "tcp://%s:%d" % [HOST, port]


func is_open() -> bool:
	return _peer != null and _peer.get_status() == StreamPeerTCP.STATUS_CONNECTED


func send(message: RLDebugMessage) -> bool:
	if not is_open():
		return false
	return _peer.put_data(DebugPackets.packet_of([name_of(message), _thread, message.to_wire()])) == OK


## Accepts the game, then reads every message that arrived.
func poll() -> void:
	if _peer == null and _server.is_listening() and _server.is_connection_available():
		_peer = _server.take_connection()
		_packets = DebugPackets.new()
		connected.emit()
	if _peer == null:
		return
	_peer.poll()
	if _peer.get_status() != StreamPeerTCP.STATUS_CONNECTED:
		_peer = null
		disconnected.emit()
		closed.emit()
		return
	var available := _peer.get_available_bytes()
	if available > 0:
		var read: Array = _peer.get_data(available)
		if read[0] == OK:
			_packets.append(read[1])
	for message: Variant in _packets.take_messages():
		if _peer == null:
			return
		if message is Array and message.size() == 3:
			_on_message(String(message[0]), int(message[1]), message[2])


func close() -> void:
	var was_open := _peer != null
	if _peer != null:
		_peer.disconnect_from_host()
	_peer = null
	_server.stop()
	port = 0
	if was_open:
		closed.emit()


func _on_message(name: String, thread: int, data: Variant) -> void:
	_thread = thread
	if name == DEBUG_ENTER:
		_peer.put_data(DebugPackets.packet_of([CONTINUE, thread, []]))
		return
	var id := id_in(name)
	if not id.is_empty() and data is Array:
		_deliver(id, data)
