@abstract
class_name RLHeadKernel
extends RefCounted
## The GDScript twin of a C# head's inference kernel (same id). Reads a branch's parameters and mask,
## writes its action values in agent units. An outside head is a class_name script extending this
## one: head_kernels.gd finds it through the global class list.

## Mirrors GodotRL.Actions.HeadPreview.
enum HeadPreview { PROBABILITIES, MEAN_AND_STD }

var branch: RLActionBranch


## The head id, the same as the C# ActionHeadKind's.
@abstract func id() -> StringName


@abstract func parameter_size() -> int


@abstract func value_size() -> int


## parameters[p_offset ...] (doubles straight from RLKernelGraph.run), mask[m_offset ...] ->
## action[a_offset ...] in agent units.
@abstract func act(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void
