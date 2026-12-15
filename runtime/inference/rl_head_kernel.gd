@abstract
class_name RLHeadKernel
extends RefCounted
## The GDScript twin of a C# head's inference kernel (same id). Reads a branch's parameters and mask,
## writes its action values in agent units. Outside heads subclass this and register their id.

## Mirrors GodotRL.Actions.HeadPreview.
enum HeadPreview { PROBABILITIES, MEAN_AND_STD }

var branch: RLActionBranch


@abstract func id() -> StringName


@abstract func parameter_size() -> int


@abstract func value_size() -> int


## parameters[p_offset ...], mask[m_offset ...] -> action[a_offset ...].
@abstract func act(parameters: PackedFloat32Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void
