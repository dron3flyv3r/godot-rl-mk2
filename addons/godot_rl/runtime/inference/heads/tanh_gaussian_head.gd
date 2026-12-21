extends RLHeadKernel
## Gaussian squashed by tanh (SAC): n means then n log stds. Deterministic: from_unit(tanh(mean));
## sampled: from_unit(tanh(mean + exp(clamp(log_std, -20, 2)) * T * N(0, 1))). Every action lies in its range.
## Listed in RLCatalog.HEAD_KERNEL_SCRIPTS.

const MIN_LOG_STD := -20.0
const MAX_LOG_STD := 2.0


func id() -> StringName:
	return &"tanh_gaussian"


func parameter_size() -> int:
	return 2 * branch.size


func value_size() -> int:
	return branch.size


func act(parameters: PackedFloat64Array, p_offset: int, _mask: PackedByteArray, _m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	var n := branch.size
	for k in n:
		var value := parameters[p_offset + k]
		if not deterministic:
			var log_std := clampf(parameters[p_offset + n + k], MIN_LOG_STD, MAX_LOG_STD)
			value += exp(log_std) * temperature * rng.randfn(0.0, 1.0)
		action[a_offset + k] = branch.from_unit(tanh(value))
