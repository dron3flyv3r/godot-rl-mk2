extends RefCounted
## Fills an agent's action values when no trainer does (inference, heuristic, random, external).
## Twin of GodotRL.Agents.IActionSource. Preloaded, no class_name.


func act(_runtime: RefCounted, _observation: PackedFloat32Array, _mask: PackedByteArray) -> PackedFloat32Array:
	push_error("action_source.act: not implemented")
	return PackedFloat32Array()
