class_name RLRange
extends RLRangeHandle
## A continuous action field read as a float: `var aim := RLRange.new(-45.0, 45.0)`.

var value := 0.0


func _rl_kind_id() -> StringName:
	return &"float"


func _rl_get() -> Variant:
	return value


func _rl_set(decided: Variant) -> void:
	value = decided
