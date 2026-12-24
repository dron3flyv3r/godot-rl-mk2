@tool
class_name RLInputs
extends RefCounted
## What the network can read: the agent's observations, and the action where a head needs it. It is what forward()
## gets as `obs`.
##
## Only what forward() reads becomes a graph input.

const RLRecorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## The graph input names (C#: ObservationKey.Vector and .Action), checked against the C# keys by the std-keys golden.
const VECTOR := &"vector"
const ACTION := &"action"

var _recorder: RLRecorder


static func _of(recorder: RLRecorder) -> RLInputs:
	var inputs := RLInputs.new()
	inputs._recorder = recorder
	return inputs


## Every number observation in one row, in the order the agent writes them.
func vector() -> RLTensor:
	return _recorder.input(VECTOR)


## One tensor observation, such as an image, by its key: the agent's own, or a sensor's.
##
## A sensor's is written under the sensor's name ("radar_sensor/radar"); the key alone finds it when one sensor writes it.
func tensor(key: RLObservationKey) -> RLTensor:
	return _recorder.input_of_key(key.name)


## Every observation: the vector first, then each tensor in name order. The action is not among them.
func observations() -> Array[RLTensor]:
	var values: Array[RLTensor] = []
	for id in _recorder.observation_ids():
		values.append(_recorder.input(id))
	return values


## The shape of each observation, in the order of observations(), without reading any.
func observation_shapes() -> Array[PackedInt32Array]:
	var shapes: Array[PackedInt32Array] = []
	for id in _recorder.observation_ids():
		shapes.append(_recorder.input_shape(id))
	return shapes


## Whether the action can be read here: only for a head that judges an action, such as SAC's.
func has_action() -> bool:
	return _recorder.has_input(ACTION)


## The action. Check has_action() first, or the network stops with network.no_action.
func action() -> RLTensor:
	return _recorder.input(ACTION, RLRecorder.NO_ACTION)
