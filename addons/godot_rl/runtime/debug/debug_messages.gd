@tool
extends RefCounted
## Every status channel message by id: the project's global classes that extend RLDebugMessage, found once. No
## registration and no list: a new report or command is a class_name script. Preloaded, no class_name.

const HeadKernels := preload("res://addons/godot_rl/runtime/inference/head_kernels.gd")

## Error: Two debug message classes use the same id.
## Fix: Give each RLDebugMessage its own id.
const DUPLICATE_ID := &"debug.duplicate_message"

static var _by_id := {}
static var _periodic: Array[Script] = []
static var _indexed := false


static func script_of(id: StringName) -> Script:
	_index()
	return _by_id.get(id)


## A new, empty message of this id; null for an id no class answers.
static func create(id: StringName) -> RLDebugMessage:
	var script := script_of(id)
	return script.new() if script != null else null


## The reports the game link sends on its own (every_msec() above 0).
static func periodic() -> Array[Script]:
	_index()
	return _periodic


static func ids() -> Array:
	_index()
	return _by_id.keys()


## Finds the messages again (a test that adds a class).
static func reindex() -> void:
	_indexed = false
	_index()


static func _index() -> void:
	if _indexed:
		return
	_indexed = true
	_by_id.clear()
	_periodic.clear()
	for script in HeadKernels.GlobalClasses.extending(&"RLDebugMessage"):
		var message: RLDebugMessage = script.new()
		var id := message.id()
		if _by_id.has(id):
			RLLog.error_once(DUPLICATE_ID, "Message id '%s' is also used by %s." % [id, _by_id[id].resource_path], script.resource_path)
			continue
		_by_id[id] = script
		if message is RLDebugReport and message.every_msec() > 0:
			_periodic.append(script)
