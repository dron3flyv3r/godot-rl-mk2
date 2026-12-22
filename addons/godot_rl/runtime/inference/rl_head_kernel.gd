@abstract
class_name RLHeadKernel
extends RefCounted
## Turns the network's output into one action, in GDScript. A class_name script that extends it is found by itself.
##
## The twin of a C# head's inference kernel (same id). head_kernels.gd finds it through the global class list.

# docs: internal
## Mirrors GodotRL.Actions.HeadPreview.
enum HeadPreview { PROBABILITIES, MEAN_AND_STD }

## The action this kernel decides: its `name`, `kind`, `size` (choices or values) and range `low` to `high`.
var branch: RLActionBranch


## You write it: the name of the head in the model file, the same as the C# head's.
@abstract func id() -> StringName


## You write it: how many numbers the network gives this action.
@abstract func parameter_size() -> int


## You write it: how many numbers the action is made of (1 for a choice).
@abstract func value_size() -> int


## Entries the action has in the mask: one per choice for a choice, none for a range. Override it when yours differs.
##
## Same default as C# ActionHeadKind.MaskSize; RLActionLayout reads it for its offsets.
func mask_size() -> int:
	return branch.size if branch.kind == RLActionBranch.ActionBranchKind.DISCRETE else 0


## Numbers a preview of the action has: one per choice, or two per value of a range. Override it when yours differs.
##
## Same default as C# ActionHeadKind.PreviewSize: probabilities of a discrete branch, mean and std of each continuous
## value.
func preview_size() -> int:
	return branch.size if branch.kind == RLActionBranch.ActionBranchKind.DISCRETE else 2 * branch.size


## You write it: read `parameters` from `p_offset` and `mask` from `m_offset`, and write the action into `action` from
## `a_offset`, in the action's own range.
@abstract func act(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void
