class_name RLObservationWriter
extends RefCounted
## Collects one agent's observation row. The first episode fixes the layout (names, sizes); later
## rows must match it. No string-named overloads.

var values := PackedFloat32Array()
var names := PackedStringArray()


func clear() -> void:
	values.resize(0)


## Adds a value (float, bool, int, Vector2, Vector3) under a key, scaled to -1..1 from its range.
func add(key: RLObservationKey, value: Variant) -> void:
	push_error("RLObservationWriter.add: not implemented")


## Adds an unnamed value as-is (prototypes).
func add_value(value: float) -> void:
	values.append(value)


func add_tensor(key: RLObservationKey, data: PackedFloat32Array) -> void:
	push_error("RLObservationWriter.add_tensor: not implemented")


func size() -> int:
	return values.size()
