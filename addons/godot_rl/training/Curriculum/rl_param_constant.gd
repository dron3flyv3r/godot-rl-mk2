@tool
class_name RLParamConstant
extends RLParamValue
## One value for every episode.

@export var value := 0.0
## For a Vector2 (x, y) or Vector3 field.
@export var vector := Vector3.ZERO


static func of(value_: float) -> RLParamConstant:
	var constant := RLParamConstant.new()
	constant.value = value_
	return constant


func kind() -> StringName:
	return &"constant"


func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"value": flat_of(value, vector, field, problems)}


func field_properties() -> Array[StringName]:
	return [&"value", &"vector"]


func describe() -> String:
	return "%s" % value
