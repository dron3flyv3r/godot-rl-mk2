class_name RLRange3
extends RLRangeHandle
## A continuous action field read as a Vector3: `var thrust := RLRange3.new(-2.0, 2.0)`.

var value := Vector3.ZERO


func _rl_kind_id() -> StringName:
	return &"vector3"


func _rl_get() -> Variant:
	return value


func _rl_set(decided: Variant) -> void:
	value = decided
