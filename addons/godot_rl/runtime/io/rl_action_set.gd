class_name RLActionSet
extends RefCounted
## An agent's actions as typed script fields. Subclass it and declare fields. Plain variables: an enum is a discrete
## branch, a bool a two-way branch, a float with @export_range a continuous value, a Vector2 or Vector3 one value per
## axis, each -1 to 1 (or the range of @export_custom(PROPERTY_HINT_RANGE, "low,high")). Handles (RLActionHandle):
## RLChoice, RLEnumChoice and RLToggle add a mask, RLRange, RLRange2 and RLRange3 a range written as numbers.
## The runtime writes the decided values into the fields before _on_actions().

var _values := PackedFloat32Array()


## The action spec: one branch per field (discrete or continuous), read through RLSchema.
func schema() -> RLSchema:
	return RLSchema.of(get_script())


# docs: hook
## Override to pick a non-default head for a field: return the RLHeadKernel script whose id() names
## the head (e.g. an outside Beta head for a bounded continuous field). null = the default head.
## Read once, when the schema is built.
func _rl_head_for(_field: StringName) -> Script:
	return null


## Writes the decided values (agent units) into the fields, reading from `offset`. Discrete values are
## choice indices, clamped into range.
func set_values(values: PackedFloat32Array, offset := 0) -> void:
	for field in schema().fields:
		var value: Variant = field.kind.decode(values, offset + field.offset, field)
		if field.is_handle:
			_handle(field)._rl_set(value)
		else:
			set(field.name, value)


## The fields as flat values (heuristic and external actions). The array is reused by the next call.
func get_values() -> PackedFloat32Array:
	var fields := schema().fields
	_values.resize(schema().size())
	for field in fields:
		var value: Variant = _handle(field)._rl_get() if field.is_handle else get(field.name)
		field.kind.encode(value, field, _values, field.offset)
	return _values


## The mask bytes of every discrete field (1 = allowed); a field without a mask allows every choice.
func write_mask(into: PackedByteArray) -> void:
	var rl_schema := schema()
	into.resize(rl_schema.mask_size())
	for field in rl_schema.fields:
		if not field.space_discrete:
			continue
		if field.maskable:
			var mask: PackedByteArray = _handle(field)._rl_mask()
			for c in field.choices:
				into[field.mask_offset + c] = mask[c]
		else:
			for c in field.choices:
				into[field.mask_offset + c] = 1


## Allows every choice again; the runtime calls it before each _write_action_mask().
func allow_all() -> void:
	for field in schema().fields:
		if field.maskable:
			_handle(field)._rl_allow_all()


func _handle(field: RLField) -> RLActionHandle:
	return get(field.name)
