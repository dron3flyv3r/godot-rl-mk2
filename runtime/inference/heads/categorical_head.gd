extends RLHeadKernel
## Categorical: masked argmax (ties: first) or masked softmax(logits / T) sample. Preloaded by
## head_kernels.gd.

## Logged once per branch when its mask allows no choice; the agent then gets choice 0.
## Error: While a model plays, the action mask allows no choice of one action.
## Fix: Leave at least one choice of each action allowed when you forbid choices.
const ALL_MASKED := &"actions.all_masked"

var _weights := PackedFloat64Array()


func id() -> StringName:
	return &"categorical"


func parameter_size() -> int:
	return branch.size


func value_size() -> int:
	return 1


func act(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int,
		deterministic: bool, temperature: float, rng: RandomNumberGenerator,
		action: PackedFloat32Array, a_offset: int) -> void:
	var best := _best_allowed(parameters, p_offset, mask, m_offset)
	if best < 0:
		RLLog.error_once(ALL_MASKED, "The action mask allows no choice.", "actions.%s" % branch.name)
		action[a_offset] = 0.0
		return
	action[a_offset] = float(best if deterministic else _sample(parameters, p_offset, mask, m_offset, best, temperature, rng))


func _allowed(mask: PackedByteArray, m_offset: int, choice: int) -> bool:
	return mask.is_empty() or mask[m_offset + choice] != 0


func _best_allowed(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int) -> int:
	var best := -1
	for c in branch.size:
		if _allowed(mask, m_offset, c) and (best < 0 or parameters[p_offset + c] > parameters[p_offset + best]):
			best = c
	return best


## softmax((logits - max) / T) over the allowed choices, walked with one uniform draw; round-off
## falls back to the last allowed choice.
func _sample(parameters: PackedFloat64Array, p_offset: int, mask: PackedByteArray, m_offset: int, best: int,
		temperature: float, rng: RandomNumberGenerator) -> int:
	if _weights.size() != branch.size:
		_weights.resize(branch.size)
	var max_logit := parameters[p_offset + best]
	var total := 0.0
	for c in branch.size:
		_weights[c] = exp((parameters[p_offset + c] - max_logit) / temperature) if _allowed(mask, m_offset, c) else 0.0
		total += _weights[c]
	var u := rng.randf() * total
	var last := best
	for c in branch.size:
		if _weights[c] <= 0.0:
			continue
		last = c
		u -= _weights[c]
		if u < 0.0:
			return c
	return last
