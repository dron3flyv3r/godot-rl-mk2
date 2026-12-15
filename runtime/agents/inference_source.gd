extends "res://addons/godot_rl/runtime/agents/action_source.gd"
## The inference action source. Preloaded, no class_name.


func act(_runtime: RefCounted, _observation: PackedFloat32Array, _mask: PackedByteArray) -> PackedFloat32Array:
	push_error("inference_source.act: not implemented")
	return PackedFloat32Array()
