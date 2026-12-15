extends RLHeadKernel
## Categorical: masked argmax (ties: first) or masked softmax(logits / T) sample. Preloaded by
## head_kernels.gd.


func id() -> StringName:
	return &"categorical"


func parameter_size() -> int:
	return branch.size


func value_size() -> int:
	return 1


func act(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	push_error("categorical_head.act: not implemented")
