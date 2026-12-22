class_name RLActionSet
extends RefCounted
## The things an agent can do, one variable for each. Extend it, declare the variables, and keep one instance on the
## agent: before every _on_actions() the variables hold what the agent chose.
##
## Plain variables: an enum is a discrete branch, a bool a two-way branch, a float with @export_range a continuous value,
## a Vector2 or Vector3 one value per axis, each -1 to 1 (or the range of @export_custom(PROPERTY_HINT_RANGE,
## "low,high")). Handles (RLActionHandle): RLChoice, RLEnumChoice and RLToggle add a mask, RLRange, RLRange2 and
## RLRange3 a range written as numbers. Names starting with "_" are skipped.

var _values := PackedFloat32Array()


# docs: internal
## The action spec: one branch per field (discrete or continuous), read through RLSchema.
func schema() -> RLSchema:
	return RLSchema.of(get_script())


# docs: hook
## Override to choose the head of a field: the part that turns the network's output into that action. Return the
## head's script, or null for the default.
##
## The script extends RLHeadKernel and its id() names the head. Read once, when the schema of the action set script is
## built, so the answer cannot change while the game runs.
func _rl_head_for(_field: StringName) -> Script:
	return null


## Fills the fields from a list of numbers, in the order the fields are declared, starting at `offset`. A choice or a
## toggle takes the number of its option, counted from 0.
##
## Continuous values are in agent units. Discrete values are clamped into the choice indices.
func set_values(values: PackedFloat32Array, offset := 0) -> void:
	for field in schema().fields:
		var value: Variant = field.kind.decode(values, offset + field.offset, field)
		if field.is_handle:
			_handle(field)._rl_set(value)
		else:
			set(field.name, value)


## The fields as one list of numbers, in the order the fields are declared. The next call reuses the same array.
##
## The heuristic and external action sources read the set through it.
func get_values() -> PackedFloat32Array:
	var fields := schema().fields
	_values.resize(schema().size())
	for field in fields:
		var value: Variant = _handle(field)._rl_get() if field.is_handle else get(field.name)
		field.kind.encode(value, field, _values, field.offset)
	return _values


# docs: internal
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


# docs: internal
## Allows every choice again; the runtime calls it before each _write_action_mask().
func allow_all() -> void:
	for field in schema().fields:
		if field.maskable:
			_handle(field)._rl_allow_all()


func _handle(field: RLField) -> RLActionHandle:
	return get(field.name)
