@tool
extends RefCounted
## Every launch mode by id: the project's global classes that extend RLLaunchMode, found once. A new mode is one
## class_name script; a duplicate id is reported and the first kept. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

## Error: Two launch modes use the same id; the second is ignored.
## Fix: Give each launch mode (RLLaunchMode) its own id.
const DUPLICATE_ID := &"launch.duplicate_mode"
## Warning: A launch request names a mode no launch mode answers to.
## Fix: Start from the Train menu; if an extension adds the mode, check that it is installed.
const UNKNOWN_MODE := &"launch.unknown_mode"

static var _by_id := {}
static var _indexed := false


## A new mode of this id; null for an id no class answers (reported once).
static func create(id: StringName) -> RLLaunchMode:
	_index()
	var script: Script = _by_id.get(id)
	if script == null:
		RLLog.warn_once(UNKNOWN_MODE, "No launch mode answers the id '%s'." % id)
		return null
	return script.new()


## One of each mode, in id order.
static func all() -> Array[RLLaunchMode]:
	_index()
	var ids := _by_id.keys()
	ids.sort()
	var modes: Array[RLLaunchMode] = []
	for id in ids:
		modes.append(_by_id[id].new())
	return modes


static func _index() -> void:
	if _indexed:
		return
	_indexed = true
	for script in GlobalClasses.extending(&"RLLaunchMode"):
		var mode: RLLaunchMode = script.new()
		if _by_id.has(mode.id()):
			RLLog.error_once(DUPLICATE_ID, "Launch mode id '%s' is also used by %s." % [mode.id(), _by_id[mode.id()].resource_path],
					script.resource_path)
			continue
		_by_id[mode.id()] = script
