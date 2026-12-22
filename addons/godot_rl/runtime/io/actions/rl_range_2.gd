class_name RLRange2
extends RLRangeHandle
## Two numbers between two ends, read as a Vector2: `var steer := RLRange2.new(-2.0, 2.0)`.

## The vector the agent chose; each axis is between `low` and `high`.
var value := Vector2.ZERO


func _rl_kind_id() -> StringName:
	return &"vector2"


func _rl_get() -> Variant:
	return value


func _rl_set(decided: Variant) -> void:
	value = decided
