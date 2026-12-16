extends RefCounted
## Fills an agent's action values when no trainer does (inference, heuristic, random, external).
## Twin of GodotRL.Agents.IActionSource. Preloaded, no class_name.


## Action values in agent units, in the action set's flat order. The array may be the source's own,
## reused by its next call.
func act(_runtime: RefCounted, _observation: PackedFloat32Array, _mask: PackedByteArray) -> PackedFloat32Array:
	push_error("action_source.act: not implemented")
	return PackedFloat32Array()


## The allowed choice nearest to `choice` (ties: the lower one); -1 when none is allowed.
static func nearest_allowed(mask: PackedByteArray, offset: int, choices: int, choice: int) -> int:
	for distance in choices:
		if choice - distance >= 0 and mask[offset + choice - distance] != 0:
			return choice - distance
		if choice + distance < choices and mask[offset + choice + distance] != 0:
			return choice + distance
	return -1
