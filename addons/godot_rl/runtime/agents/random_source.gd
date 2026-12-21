extends "res://addons/godot_rl/runtime/agents/action_source.gd"
## The random action source (TRAIN mode without a session): uniform over the allowed choices and over
## each continuous range. Preloaded, no class_name.

var rng: RandomNumberGenerator
var _values := PackedFloat32Array()


func _init(rng_: RandomNumberGenerator) -> void:
	rng = rng_


func act(runtime: RefCounted, _observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	var rl_schema: RLSchema = runtime.action_set().schema()
	_values.resize(rl_schema.size())
	for field in rl_schema.fields:
		if field.space_discrete:
			_values[field.offset] = _allowed_choice(mask, field)
		else:
			for k in field.size:
				_values[field.offset + k] = rng.randf_range(field.low, field.high)
	return _values


func _allowed_choice(mask: PackedByteArray, field: RLField) -> int:
	var allowed := 0
	for c in field.choices:
		allowed += mask[field.mask_offset + c]
	var pick := rng.randi_range(0, maxi(allowed - 1, 0))
	for c in field.choices:
		if mask[field.mask_offset + c] != 0:
			if pick == 0:
				return c
			pick -= 1
	return 0
