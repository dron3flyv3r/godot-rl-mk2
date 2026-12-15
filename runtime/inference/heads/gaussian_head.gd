extends RLHeadKernel
## Gaussian (unsquashed): n means then n log stds. Deterministic: from_unit(clamp(mean, -1, 1));
## sampled: from_unit(clamp(mean + exp(clamp(log_std, -20, 2)) * T * N(0, 1), -1, 1)). Preloaded by
## head_kernels.gd.

const MIN_LOG_STD := -20.0
const MAX_LOG_STD := 2.0


func id() -> StringName:
	return &"gaussian"


func parameter_size() -> int:
	return 2 * branch.size


func value_size() -> int:
	return branch.size


func act(parameters: PackedFloat32Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	push_error("gaussian_head.act: not implemented")
