@tool
# docs: internal
class_name RLObservationRangeRule
extends RLSceneCheckRule
## Every value of each agent's row, its sensors' and its tensors' included, against the range its key declares: a value
## outside it is a warning (the policy sees it clamped), counted over the check's steps; a value that is not finite
## is an error. An image has thousands of values and is normally a picture, so it is first compared as a whole.

## Warning: An observation went outside the range its key declares; the policy sees it clamped to the range.
## Fix: Widen the observation's range where its key is declared, so it holds every value the game makes, or scale the
## value into the range before adding it.
const OUT_OF_RANGE := &"observation.out_of_range"
## Error: An observation is infinite or NaN (not a number).
## Fix: Guard the computation behind the value: a division by zero or a missing node gives infinity or NaN.
const NOT_FINITE := &"observation.not_finite"

const LAST_VALUE_DECIMALS := 4

## "agent path:value name" -> [times outside, last value, low, high, value name]
var _outside := {}


func order() -> int:
	return 20


func observe_agent(agent: Node, _core: RefCounted, writer: RLObservationWriter, check: RLSceneCheck) -> void:
	for i in writer.raw_values.size():
		var value_name := writer.names[i] if i < writer.names.size() else str(i)
		_check_value(agent, value_name, writer.raw_values[i], writer.raw_low[i], writer.raw_high[i], check)
	var offset := 0
	for i in writer.tensor_keys.size():
		var key: RLObservationKey = writer.tensor_keys[i]
		var tensor_name := writer.tensor_names[i] if i < writer.tensor_names.size() else String(key.name)
		var is_picture := key.is_image and _holds_a_picture(writer.raw_tensor_values.slice(offset, offset + key.size))
		for j in 0 if is_picture else key.size:
			if offset + j < writer.raw_tensor_values.size():
				_check_value(agent, tensor_name, writer.raw_tensor_values[offset + j], key.low, key.high, check)
		offset += key.size


func finish(_status: RefCounted, check: RLSceneCheck) -> void:
	for path in _outside:
		var seen: Array = _outside[path]
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, OUT_OF_RANGE, path,
				"The observation '%s' went outside its range %s..%s in %d of %d steps (last %s); the policy sees it clamped."
				% [seen[4], seen[2], seen[3], seen[0], maxi(check.ticks, 1), String.num(seen[1], LAST_VALUE_DECIMALS)]))


## Whether every value is one that a picture file could hold (0 to 1 in 256 steps): then each is in range and finite.
static func _holds_a_picture(values: PackedFloat32Array) -> bool:
	if values.is_empty():
		return false
	var image := Image.create_from_data(values.size(), 1, false, Image.FORMAT_RF, values.to_byte_array())
	image.convert(Image.FORMAT_R8)
	image.convert(Image.FORMAT_RF)
	return image.get_data().to_float32_array() == values


func _check_value(agent: Node, value_name: String, value: float, low: float, high: float, check: RLSceneCheck) -> void:
	var path := "%s:%s" % [agent.get_path(), value_name]
	if not is_finite(value):
		check.add(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NOT_FINITE, path, "The observation '%s' is %s." % [value_name, value]))
	elif value < low or value > high:
		var seen: Array = _outside.get_or_add(path, [0, value, low, high, value_name])
		seen[0] += 1
		seen[1] = value
