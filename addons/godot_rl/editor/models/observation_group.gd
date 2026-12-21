@tool
extends RefCounted
## Observation values that belong together, for the card of what a model expects: the names a model lists one per value
## ("rays/distance/0", "rays/distance/1", "to_goal/0") collapsed to one group per source ("rays/distance" 2 values,
## "to_goal" 1). Preloaded, no class_name.

var group_name := ""
var size := 0


## The groups of `names` in order; a model that names none is one group "vector" of `fallback_size` values.
static func of(names: PackedStringArray, fallback_size: int) -> Array[RefCounted]:
	var groups: Array[RefCounted] = []
	if names.is_empty():
		groups.append(_make("vector", fallback_size))
		return groups
	for observation in names:
		var source := _source_of(observation)
		if not groups.is_empty() and groups[-1].group_name == source:
			groups[-1].size += 1
		else:
			groups.append(_make(source, 1))
	return groups


## "rays/distance/12" -> "rays/distance"; a name without a trailing index is its own source.
static func _source_of(observation: String) -> String:
	var slash := observation.rfind("/")
	if slash > 0 and observation.substr(slash + 1).is_valid_int():
		return observation.left(slash)
	return observation


static func _make(name: String, size_: int) -> RefCounted:
	var group: RefCounted = load("res://addons/godot_rl/editor/models/observation_group.gd").new()
	group.group_name = name
	group.size = size_
	return group
