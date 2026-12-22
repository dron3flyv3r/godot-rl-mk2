@tool
class_name RLParamRamp
extends RLParamValue
## A value that moves from From to To over a number of training steps, then stays at To. It moves in the
## lesson that sets it (in the base: in the first lesson), and that lesson's goal waits until it arrived.
## Every episode of one moment gets the same value; a whole-number parameter is rounded.

## The value at the start.
@export var from := 0.0
## The value at the end.
@export var to := 1.0
## The start for a Vector2 (x, y) or Vector3 parameter.
@export var from_vector := Vector3.ZERO
## The end for a Vector2 or Vector3 parameter.
@export var to_vector := Vector3.ONE
## How many training steps the way from the start to the end takes.
@export_range(1, 1000000000, 1, "or_greater") var steps := 100000


## A ramp for a number parameter.
static func over(from_: float, to_: float, steps_: int) -> RLParamRamp:
	var ramp := RLParamRamp.new()
	ramp.from = from_
	ramp.to = to_
	ramp.steps = steps_
	return ramp


# docs: internal
func kind() -> StringName:
	return &"ramp"


# docs: internal
func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"from": flat_of(from, from_vector, field, problems), &"to": flat_of(to, to_vector, field, problems), &"steps": steps}


# docs: internal
func field_properties() -> Array[StringName]:
	return [&"from", &"to", &"from_vector", &"to_vector"]


# docs: internal
func describe() -> String:
	return "%s → %s over %d steps" % [from, to, steps]
