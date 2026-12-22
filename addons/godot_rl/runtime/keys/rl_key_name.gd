@tool
# docs: internal
class_name RLKeyName
extends RefCounted
## The C# key-name rule (GodotRL.Keys.KeyName, path form) in GDScript: segments split by "/", each lowercase
## snake_case; the first may be a dotted owner ("lab.rnd/bonus"). Every name that becomes a C# key passes it. A name
## derived from another key ("knob/lab.epsilon", "reward/lab.bonus") keeps that key's dotted owner after the prefix.

const DERIVED_PREFIXES: Array[String] = ["knob", "reward", "head", "setting"]

static var _segment := RegEx.create_from_string("^[a-z0-9][a-z0-9_]*$")
static var _not_snake := RegEx.create_from_string("[^a-z0-9]+")


static func is_valid_path(name: StringName) -> bool:
	var text := String(name)
	if text.is_empty():
		return false
	var segments := text.split("/")
	for s in segments.size():
		var owned := s == 0 or (s == 1 and segments.size() == 2 and DERIVED_PREFIXES.has(segments[0]))
		var parts: PackedStringArray = segments[s].split(".") if owned else PackedStringArray([segments[s]])
		for part in parts:
			if _segment.search(part) == null:
				return false
	return true


## A key segment made from any text, a node name for one: "Eyes" -> "eyes", "CameraSensor2D" -> "camera_sensor_2d",
## "Left Eye" -> "left_eye". Empty when the text has no letter or digit.
static func segment_of(text: String) -> String:
	return _not_snake.sub(text.to_snake_case(), "_", true).lstrip("_").rstrip("_")
