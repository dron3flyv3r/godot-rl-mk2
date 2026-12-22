@tool
class_name RLParamRange
extends RLParamValue
## A random value between min and max, each as likely as any other. A whole-number parameter (int, enum,
## bool) gets whole values, both ends included.

## The smallest value drawn.
@warning_ignore("shadowed_global_identifier")
@export var min := 0.0
## The largest value drawn.
@warning_ignore("shadowed_global_identifier")
@export var max := 1.0
## The lower corner for a Vector2 (x, y) or Vector3 parameter; each part is drawn on its own.
@export var min_vector := Vector3.ZERO
## The upper corner for a Vector2 or Vector3 parameter.
@export var max_vector := Vector3.ONE


## A range for a number parameter.
static func between(min_: float, max_: float) -> RLParamRange:
	var range_ := RLParamRange.new()
	range_.min = min_
	range_.max = max_
	return range_


# docs: internal
func kind() -> StringName:
	return &"range"


# docs: internal
func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"min": flat_of(min, min_vector, field, problems), &"max": flat_of(max, max_vector, field, problems)}


# docs: internal
func field_properties() -> Array[StringName]:
	return [&"min", &"max", &"min_vector", &"max_vector"]


# docs: internal
func describe() -> String:
	return "%s … %s" % [min, max]
