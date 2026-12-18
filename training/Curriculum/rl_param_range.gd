@tool
class_name RLParamRange
extends RLParamValue
## A uniform draw between min and max, both included. A whole-number field (int, enum, bool) draws whole
## values: every one between the two equally often.

@warning_ignore("shadowed_global_identifier")
@export var min := 0.0
@warning_ignore("shadowed_global_identifier")
@export var max := 1.0
## For a Vector2 (x, y) or Vector3 field: each component is drawn on its own.
@export var min_vector := Vector3.ZERO
@export var max_vector := Vector3.ONE


static func between(min_: float, max_: float) -> RLParamRange:
	var range_ := RLParamRange.new()
	range_.min = min_
	range_.max = max_
	return range_


func kind() -> StringName:
	return &"range"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"min": flat_of(min, min_vector, field, problems), &"max": flat_of(max, max_vector, field, problems)}


func field_properties() -> Array[StringName]:
	return [&"min", &"max", &"min_vector", &"max_vector"]


func describe() -> String:
	return "%s … %s" % [min, max]
