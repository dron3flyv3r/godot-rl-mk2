@tool
class_name RLParamRamp
extends RLParamValue
## Moves from `from` to `to` over `steps` training steps of the lesson that sets it (a base ramp: the first
## lesson), then stays at `to`. Every episode of one moment draws the same value; a whole-number field
## rounds. The lesson's goal waits until its ramps reached their end.

@export var from := 0.0
@export var to := 1.0
## For a Vector2 (x, y) or Vector3 field.
@export var from_vector := Vector3.ZERO
@export var to_vector := Vector3.ONE
@export_range(1, 1000000000, 1, "or_greater") var steps := 100000


static func over(from_: float, to_: float, steps_: int) -> RLParamRamp:
	var ramp := RLParamRamp.new()
	ramp.from = from_
	ramp.to = to_
	ramp.steps = steps_
	return ramp


func kind() -> StringName:
	return &"ramp"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"from": flat_of(from, from_vector, field, problems), &"to": flat_of(to, to_vector, field, problems), &"steps": steps}


func field_properties() -> Array[StringName]:
	return [&"from", &"to", &"from_vector", &"to_vector"]


func describe() -> String:
	return "%s → %s over %d steps" % [from, to, steps]
