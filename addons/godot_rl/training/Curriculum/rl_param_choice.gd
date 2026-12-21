@tool
class_name RLParamChoice
extends RLParamValue
## One of a list of values, by weight (all equal when no weights are set).

@export var options := PackedFloat64Array()
## For a Vector2 (x, y) or Vector3 field.
@export var vector_options := PackedVector3Array()
## One per option; empty: every option equally often.
@export var weights := PackedFloat64Array()


static func among(options_: PackedFloat64Array, weights_ := PackedFloat64Array()) -> RLParamChoice:
	var choice := RLParamChoice.new()
	choice.options = options_
	choice.weights = weights_
	return choice


func kind() -> StringName:
	return &"choice"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	var flat := PackedFloat32Array()
	var count := vector_options.size() if field.size > 1 else options.size()
	for i in count:
		var number: float = options[i] if field.size == 1 else 0.0
		var vector: Vector3 = vector_options[i] if field.size > 1 else Vector3.ZERO
		flat.append_array(flat_of(number, vector, field, problems))
	return {&"options": flat, &"weights": weights}


func field_properties() -> Array[StringName]:
	return [&"options", &"vector_options"]


func describe() -> String:
	return "one of %s" % [options]
