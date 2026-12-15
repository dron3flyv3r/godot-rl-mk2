class_name RLActionSet
extends RefCounted
## An agent's actions as typed script fields. Subclass it and declare fields: an enum or RLChoice is a
## discrete branch, a bool or RLToggle a two-way branch, a float with @export_range a continuous value,
## an RLRange a continuous float or vector (RLRange.vector2(-1, 1): @export_range cannot annotate a Vector2).
## The runtime writes the decided values into the fields before _on_actions().


## The action spec: one branch per field (discrete or continuous), read through RLSchema.
func schema() -> RLSchema:
	return RLSchema.of(get_script())


## Override to pick a non-default head for a field: return the RLHeadKernel script whose id() names
## the head (e.g. an outside Beta head for a bounded continuous field). null = the default head.
## Read once, when the schema is built.
func _rl_head_for(_field: StringName) -> Script:
	return null


## Writes the decided values (agent units) into the fields.
func set_values(values: PackedFloat32Array) -> void:
	push_error("RLActionSet.set_values: not implemented")


## The fields as flat values (heuristic and external actions).
func get_values() -> PackedFloat32Array:
	push_error("RLActionSet.get_values: not implemented")
	return PackedFloat32Array()


## The mask bytes of every maskable field (1 = allowed).
func write_mask(into: PackedByteArray) -> void:
	push_error("RLActionSet.write_mask: not implemented")
