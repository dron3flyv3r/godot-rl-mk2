@tool
class_name RLParamConstant
extends RLParamValue
## Every episode gets the same value.

## The value of a number, whole number, enum or bool parameter.
@export var value := 0.0
## The value of a Vector2 (x, y) or Vector3 parameter.
@export var vector := Vector3.ZERO


## A constant for a number parameter.
static func of(value_: float) -> RLParamConstant:
	var constant := RLParamConstant.new()
	constant.value = value_
	return constant


# docs: internal
func kind() -> StringName:
	return &"constant"


# docs: internal
func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary:
	return {&"value": flat_of(value, vector, field, problems)}


# docs: internal
func field_properties() -> Array[StringName]:
	return [&"value", &"vector"]


# docs: internal
func describe() -> String:
	return "%s" % value
