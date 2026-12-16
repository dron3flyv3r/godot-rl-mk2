extends "res://addons/godot_rl/runtime/agents/action_source.gd"
## The external action source: values decided outside the agent (the C# stepper's batch, through
## agent_stepper.gd apply_actions()). Holds the last received row. Preloaded, no class_name.

var _values := PackedFloat32Array()


## Copies one agent's row out of the batch.
func receive(values: PackedFloat32Array, offset: int, size: int) -> void:
	_values.resize(size)
	for k in size:
		_values[k] = values[offset + k]


func act(_runtime: RefCounted, _observation: PackedFloat32Array, _mask: PackedByteArray) -> PackedFloat32Array:
	return _values
