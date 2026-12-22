@tool
class_name RLParamChoice
extends RLParamValue
## One of a list of values, picked at random by weight.

## The values to pick from, for a number, whole number, enum or bool parameter.
@export var options := PackedFloat64Array()
## The values to pick from, for a Vector2 (x, y) or Vector3 parameter.
@export var vector_options := PackedVector3Array()
## How often each option is picked, one weight for each. Empty: all equally often.
@export var weights := PackedFloat64Array()


## A choice between numbers, with optional weights.
static func among(options_: PackedFloat64Array, weights_ := PackedFloat64Array()) -> RLParamChoice:
	var choice := RLParamChoice.new()
	choice.options = options_
	choice.weights = weights_
	return choice


# docs: internal
func kind() -> StringName:
	return &"choice"


# docs: internal
func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	var flat := PackedFloat32Array()
	var count := vector_options.size() if field.size > 1 else options.size()
	for i in count:
		var number: float = options[i] if field.size == 1 else 0.0
		var vector: Vector3 = vector_options[i] if field.size > 1 else Vector3.ZERO
		flat.append_array(flat_of(number, vector, field, problems))
	return {&"options": flat, &"weights": weights}


# docs: internal
func field_properties() -> Array[StringName]:
	return [&"options", &"vector_options"]


# docs: internal
func describe() -> String:
	return "one of %s" % [options]
